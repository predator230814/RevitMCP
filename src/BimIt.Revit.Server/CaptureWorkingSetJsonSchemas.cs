using System.Text.Json;

namespace BimIt.Revit.Server;

internal static class CaptureWorkingSetJsonSchemas
{
    public static JsonElement Input { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["document_id", "source"],
          "properties": {
            "instance_id": { "type": ["string", "null"], "minLength": 1 },
            "document_id": { "type": "string", "minLength": 1 },
            "source": { "type": "string", "minLength": 1, "maxLength": 8000 },
            "source_set_id": { "type": ["string", "null"], "minLength": 1 }
          }
        }
        """);

    public static JsonElement Output { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["result", "source_sha256", "cache_key", "policy_version", "revit_api", "compile_outcome", "duration_ms", "result_characters"],
          "properties": {
            "result": {},
            "source_sha256": { "type": "string", "pattern": "^[0-9a-f]{64}$" },
            "cache_key": { "type": "string", "pattern": "^[0-9a-f]{64}$" },
            "policy_version": { "type": "integer", "enum": [8] },
            "revit_api": {
              "type": "object",
              "additionalProperties": false,
              "required": ["name", "version"],
              "properties": {
                "name": { "type": "string", "const": "RevitAPI" },
                "version": { "type": "string", "enum": ["26.5.0.0", "26.5.10.0"] }
              }
            },
            "compile_outcome": { "type": "string", "const": "success" },
            "duration_ms": { "type": "integer", "minimum": 0 },
            "result_characters": { "type": "integer", "minimum": 0, "maximum": 16000 },
            "working_set": {
              "type": "object",
              "additionalProperties": false,
              "required": ["set_id", "member_count", "host_count", "linked_count", "expires_at", "membership_sha256"],
              "properties": {
                "set_id": { "type": "string" },
                "member_count": { "type": "integer", "minimum": 0 },
                "host_count": { "type": "integer", "minimum": 0 },
                "linked_count": { "type": "integer", "minimum": 0 },
                "expires_at": { "type": "string" },
                "membership_sha256": { "type": "string", "pattern": "^[0-9a-f]{64}$" }
              }
            },
            "source_set": {
              "type": "object",
              "additionalProperties": false,
              "required": ["member_count", "host_count", "linked_count", "membership_sha256", "expires_at"],
              "properties": {
                "member_count": { "type": "integer", "minimum": 0 },
                "host_count": { "type": "integer", "minimum": 0 },
                "linked_count": { "type": "integer", "minimum": 0 },
                "membership_sha256": { "type": "string", "pattern": "^[0-9a-f]{64}$" },
                "expires_at": { "type": "string" }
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
