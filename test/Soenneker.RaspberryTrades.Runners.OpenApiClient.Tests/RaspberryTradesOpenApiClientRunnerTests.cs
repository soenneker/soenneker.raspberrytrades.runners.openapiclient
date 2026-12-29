using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Soenneker.RaspberryTrades.Runners.OpenApiClient.Utils;

namespace Soenneker.RaspberryTrades.Runners.OpenApiClient.Tests;

public sealed class RaspberryTradesOpenApiClientRunnerTests
{
    [Test]
    public async Task AttachesMissingResponsesAndKeepsExistingSchemas()
    {
        JsonObject document = JsonNode.Parse("""
            {
              "paths": {
                "/api/v1/guidance/{ticker}":{"get":{"responses":{"200":{"description":"Guidance"}}}},
                "/api/v1/financials/{ticker}":{"get":{"responses":{"200":{"content":{"application/json":{"schema":{"type":"string"}}}}}}}
              },
              "components":{"schemas":{}}
            }
            """)!.AsObject();
        JsonObject definitions = JsonNode.Parse("""
            {"GuidanceResponse":{"properties":{"detail":{"$ref":"#/$defs/Detail"}}},"Detail":{"type":"string"}}
            """)!.AsObject();
        RaspberryTradesSpecification.ApplyDefinitions(document, definitions);
        JsonNode paths = document["paths"]!;
        JsonNode guidance = paths["/api/v1/guidance/{ticker}"]!["get"]!["responses"]!["200"]!;
        JsonNode financials = paths["/api/v1/financials/{ticker}"]!["get"]!["responses"]!["200"]!;
        JsonNode model = document["components"]!["schemas"]!["GuidanceResponse"]!;
        await Assert.That(guidance["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>()).IsEqualTo("#/components/schemas/GuidanceResponse");
        await Assert.That(financials["content"]!["application/json"]!["schema"]!["type"]!.GetValue<string>()).IsEqualTo("string");
        await Assert.That(model["properties"]!["detail"]!["$ref"]!.GetValue<string>()).IsEqualTo("#/components/schemas/Detail");
    }
}
