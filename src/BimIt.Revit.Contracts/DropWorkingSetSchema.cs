using System.Text.Json;

namespace BimIt.Revit.Contracts;

public static class DropWorkingSetSchema
{
    public static JsonElement Input { get; } = JsonSerializer.Deserialize<JsonElement>(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["document_id", "set_id"],
          "properties": {
            "instance_id": { "type": ["string", "null"], "minLength": 1 },
            "document_id": { "type": "string", "minLength": 1 },
            "set_id": { "type": "string", "minLength": 1 }
          }
        }
        """);

    public static JsonElement Output { get; } = JsonSerializer.Deserialize<JsonElement>(
        """
        {"type":"object","additionalProperties":false,"required":["dropped"],"properties":{"dropped":{"type":"boolean","const":true}}}
        """);
}
