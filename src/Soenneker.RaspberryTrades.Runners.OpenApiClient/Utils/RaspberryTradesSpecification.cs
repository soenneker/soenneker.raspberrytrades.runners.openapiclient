using System;
using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.RaspberryTrades.Runners.OpenApiClient.Utils;

internal static class RaspberryTradesSpecification
{
    public static async Task<JsonObject> Download(HttpClient http, string url, string schemaUrl, CancellationToken cancellationToken)
    {
        JsonObject document = JsonNode.Parse(await http.GetStringAsync(url, cancellationToken))!.AsObject();
        string schema = await http.GetStringAsync(schemaUrl, cancellationToken);
        ApplyDefinitions(document, JsonNode.Parse(schema)!["$defs"]!.AsObject());
        return document;
    }

    // The provider publishes the SEC response types as a separate JSON Schema document.
    internal static void ApplyDefinitions(JsonObject document, JsonObject definitions)
    {
        JsonObject schemas = document["components"]!["schemas"]!.AsObject();
        foreach (var definition in definitions)
        {
            JsonNode copy = definition.Value!.DeepClone();
            RewriteReferences(copy);
            if (!schemas.TryAdd(definition.Key, copy) && !JsonNode.DeepEquals(schemas[definition.Key], copy))
                throw new InvalidDataException($"Conflicting Raspberry Trades schema {definition.Key}.");
        }

        JsonObject paths = document["paths"]!.AsObject();
        SupplyResponse("/api/v1/companies/search", "CompanySearchResponse");
        SupplyResponse("/api/v1/companies/{ticker}", "CompanyLookupResponse");
        SupplyResponse("/api/v1/filings/{identifier}", "CompanyFilingsResponse");
        SupplyResponse("/api/v1/filings/{identifier}/items", "FilingItemsResponse");
        SupplyResponse("/api/v1/financials/{ticker}", "FinancialsResponse");
        SupplyResponse("/api/v1/insider-trades/{ticker}", "InsiderTradesResponse");
        SupplyResponse("/api/v1/guidance/{ticker}", "GuidanceResponse");
        SupplyResponse("/api/v1/earnings-brief/{ticker}", "EarningsBriefResponse");
        SupplyResponse("/api/v1/institutional-managers/{cik}/holdings", "InstitutionalHoldingsResponse");

        void SupplyResponse(string path, string name)
        {
            if (paths[path]?["get"]?["responses"]?["200"] is not JsonObject response || response.ContainsKey("$ref"))
                return;

            JsonNode content = response["content"] ??= new JsonObject();
            JsonNode media = content["application/json"] ??= new JsonObject();
            if (media["schema"] != null)
                return;

            if (!schemas.ContainsKey(name))
                throw new InvalidDataException($"Missing Raspberry Trades schema {name}.");

            media["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{name}" };
        }
    }

    private static void RewriteReferences(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            const string prefix = "#/$defs/";
            if (obj["$ref"]?.GetValue<string>() is string reference && reference.StartsWith(prefix, StringComparison.Ordinal))
                obj["$ref"] = "#/components/schemas/" + reference[prefix.Length..];

            foreach (var child in obj)
                RewriteReferences(child.Value);
        }
        else if (node is JsonArray array)
        {
            foreach (JsonNode? child in array)
                RewriteReferences(child);
        }
    }
}
