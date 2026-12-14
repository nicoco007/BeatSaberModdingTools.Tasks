using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Build.Framework;

namespace BeatSaberModdingTools.Tasks.Utilities
{
    /// <summary>
    /// Utilities for parsing things.
    /// </summary>
    internal static class ParseUtil
    {
        /// <summary>
        /// Parses a string collection, rejecting null or whitespace entries.
        /// </summary>
        public static string[] ParseStringCollection(string[] values, string propertyName)
        {
            if (values == null || values.Length == 0)
                return null;

            for (int i = 0; i < values.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(values[i]))
                    throw new ManifestValidationException($"{propertyName} entry at index {i} must not be null or empty.");
            }

            return values;
        }

        /// <summary>
        /// Parses a JSON object string.
        /// </summary>
        public static JsonObject ParseJsonObject(string json, string propertyName)
        {
            return JsonNode.Parse(json) as JsonObject
                ?? throw new JsonException($"The '{propertyName}' input must be a JSON object.");
        }

        /// <summary>
        /// Parses a collection of <see cref="ITaskItem"/> into a dictionary of (Include, Version).
        /// </summary>
        /// <param name="items"></param>
        /// <param name="propName"></param>
        /// <returns></returns>
        public static Dictionary<string, string> ParseModVersionRangeCollection(IList<ITaskItem> items, string propName)
        {
            if (items == null || items.Count == 0)
                return null;

            var dict = new Dictionary<string, string>(items.Count);

            foreach (var item in items)
            {
                if (item == null)
                {
                    throw new ManifestValidationException($"{propName} contains a null entry.");
                }

                if (!TryParseModId(item, out KeyValuePair<string, string> data))
                {
                    throw new ManifestValidationException($"{propName} entry '{item.ItemSpec}' is not valid (example: '<{propName ?? "PropertyName"} Include=\"ModID\" Version=\"^1.2.3\" />)");
                }

                dict[data.Key] = data.Value;
            }

            return dict.Count > 0 ? dict : null;
        }

        /// <summary>
        /// Parses an <see cref="ITaskItem"/> into (Include, Version).
        /// </summary>
        /// <param name="item"></param>
        /// <param name="data"></param>
        /// <returns></returns>
        private static bool TryParseModId(ITaskItem item, out KeyValuePair<string, string> data)
        {
            data = default;
            if (item == null)
                return false;

            string name = item.ItemSpec;
            string version = item.GetMetadata("Version");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version))
                return false;
            data = new KeyValuePair<string, string>(name, version);
            return true;
        }
    }
}
