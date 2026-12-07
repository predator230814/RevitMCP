using System.Text.Json;

namespace BimIt.Revit.Server;

internal static class GetSelectionJsonSchemas
{
    public static JsonElement Input { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "instance_id": { "type": ["string", "null"] },
            "document_id": { "type": ["string", "null"] },
            "limit": {
              "type": "integer",
              "default": 25,
              "minimum": 1,
              "maximum": 100
            },
            "include_linked": { "type": ["boolean", "null"] }
          }
        }
        """);

    public static JsonElement Output { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["context", "selected_count", "truncated", "element_refs"],
          "properties": {
            "context": {
              "type": "object",
              "additionalProperties": false,
              "required": ["instance_id", "document_id"],
              "properties": {
                "instance_id": { "type": "string" },
                "document_id": { "type": "string" }
              }
            },
            "selected_count": { "type": "integer", "minimum": 0 },
            "truncated": { "type": "boolean" },
            "element_refs": {
              "type": "array",
              "maxItems": 100,
              "items": { "type": "string" }
            },
            "linked": {
              "type": "object",
              "additionalProperties": false,
              "required": ["selection_kind", "selected_count", "truncated", "linked_element_refs", "unsupported_count", "unsupported_reasons"],
              "properties": {
                "selection_kind": { "type": "string", "enum": ["empty", "host", "linked", "mixed"] },
                "selected_count": { "type": "integer", "minimum": 0 },
                "truncated": { "type": "boolean" },
                "linked_element_refs": {
                  "type": "array",
                  "maxItems": 100,
                  "items": { "type": "string" }
                },
                "unsupported_count": { "type": "integer", "minimum": 0 },
                "unsupported_reasons": {
                  "type": "object",
                  "additionalProperties": { "type": "integer", "minimum": 1 }
                }
              }
            }
          }
        }
        """);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
