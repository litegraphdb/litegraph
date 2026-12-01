namespace LiteGraph.McpServer.Classes
{
    using System;
    using System.Text.Json;
    using LiteGraph.Sdk;
    using Voltaic.Core;

    /// <summary>
    /// Helper methods for LiteGraph MCP Server.
    /// </summary>
    internal static class LiteGraphMcpServerHelpers
    {
        /// <summary>
        /// Converts Voltaic tool-call parameters into a JSON element for property navigation.
        /// Returns null when no parameters were supplied (null, empty, or JSON null).
        /// </summary>
        /// <param name="parameters">Tool-call parameters supplied by Voltaic; may be null.</param>
        /// <returns>The parameters as a detached JSON element, or null.</returns>
        /// <exception cref="JsonException">Thrown when the parameters are not valid JSON.</exception>
        public static JsonElement? ToJsonElement(RpcParameters? parameters)
        {
            if (parameters == null || !parameters.HasValue) return null;
            using (JsonDocument document = JsonDocument.Parse(parameters.RawJson!))
            {
                JsonElement element = document.RootElement;
                if (element.ValueKind == JsonValueKind.Null || element.ValueKind == JsonValueKind.Undefined) return null;
                return element.Clone();
            }
        }

        /// <summary>
        /// Resolves the optional dataQuery tool argument (full-text search over Data) for search, read-first, and enumerate tools.
        /// A non-empty dataQuery argument overrides the DataQuery value inside the serialized request.
        /// </summary>
        /// <param name="args">Tool arguments; may be null.</param>
        /// <param name="current">DataQuery value from the deserialized request; may be null.</param>
        /// <returns>The DataQuery to send, or null for no text filter.</returns>
        /// <exception cref="ArgumentException">Thrown when dataQuery is present and is not a string.</exception>
        public static string? ResolveDataQuery(JsonElement? args, string? current)
        {
            if (!args.HasValue || args.Value.ValueKind != JsonValueKind.Object) return current;
            if (!args.Value.TryGetProperty("dataQuery", out JsonElement prop)) return current;
            if (prop.ValueKind == JsonValueKind.Null) return current;
            if (prop.ValueKind != JsonValueKind.String) throw new ArgumentException("dataQuery must be a string.");
            string? value = prop.GetString();
            return String.IsNullOrWhiteSpace(value) ? current : value;
        }

        /// <summary>
        /// Gets a GUID from JSON element, throwing if not present.
        /// </summary>
        public static Guid GetGuidRequired(JsonElement element, string propertyName)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement prop))
                throw new ArgumentException($"Required parameter '{propertyName}' is missing");
            
            string? guidStr = prop.GetString();
            if (string.IsNullOrEmpty(guidStr) || !Guid.TryParse(guidStr, out Guid guid))
                throw new ArgumentException($"Invalid GUID format for '{propertyName}'");
            
            return guid;
        }

        /// <summary>
        /// Gets an optional GUID from JSON element, returning null if not present or invalid.
        /// </summary>
        public static Guid? GetGuidOptional(JsonElement element, string propertyName)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement prop))
                return null;
            
            string? guidStr = prop.GetString();
            if (string.IsNullOrEmpty(guidStr) || !Guid.TryParse(guidStr, out Guid guid))
                return null;
            
            return guid;
        }

        /// <summary>
        /// Gets a boolean from JSON element, returning default if not present.
        /// </summary>
        public static bool GetBoolOrDefault(JsonElement element, string propertyName, bool defaultValue = false)
        {
            if (element.TryGetProperty(propertyName, out JsonElement prop))
                return prop.GetBoolean();
            return defaultValue;
        }

        /// <summary>
        /// Gets an integer from JSON element, returning default if not present.
        /// </summary>
        public static int GetIntOrDefault(JsonElement element, string propertyName, int defaultValue = 0)
        {
            if (element.TryGetProperty(propertyName, out JsonElement prop))
                return prop.GetInt32();
            return defaultValue;
        }

        /// <summary>
        /// Gets an EnumerationOrderEnum from JSON element, returning default if not present or invalid.
        /// </summary>
        public static EnumerationOrderEnum GetEnumerationOrderOrDefault(JsonElement element, string propertyName, EnumerationOrderEnum defaultValue = EnumerationOrderEnum.CreatedDescending)
        {
            if (element.TryGetProperty(propertyName, out JsonElement prop))
            {
                string? orderStr = prop.GetString();
                if (!string.IsNullOrEmpty(orderStr) && Enum.TryParse<EnumerationOrderEnum>(orderStr, out EnumerationOrderEnum parsedOrder))
                    return parsedOrder;
            }
            return defaultValue;
        }

        /// <summary>
        /// Gets enumeration order and skip parameters from JSON element.
        /// </summary>
        public static (EnumerationOrderEnum order, int skip) GetEnumerationParams(JsonElement element, EnumerationOrderEnum defaultOrder = EnumerationOrderEnum.CreatedDescending, int defaultSkip = 0)
        {
            EnumerationOrderEnum order = GetEnumerationOrderOrDefault(element, "order", defaultOrder);
            int skip = GetIntOrDefault(element, "skip", defaultSkip);
            return (order, skip);
        }

        /// <summary>
        /// Gets the maxResults parameter from an optional JSON element.
        /// Returns 1000 when not present or outside the 1-1000 range.
        /// </summary>
        public static int GetMaxResults(JsonElement? element)
        {
            if (element == null) return 1000;
            int value = GetIntOrDefault(element.Value, "maxResults", 1000);
            if (value < 1 || value > 1000) value = 1000;
            return value;
        }

        /// <summary>
        /// Gets the continuationToken parameter (GUID) from an optional JSON element.
        /// Returns null when not present or invalid.
        /// </summary>
        public static Guid? GetContinuationToken(JsonElement? element)
        {
            if (element == null) return null;
            return GetGuidOptional(element.Value, "continuationToken");
        }
    }
}

