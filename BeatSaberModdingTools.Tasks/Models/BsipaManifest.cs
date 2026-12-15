using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BeatSaberModdingTools.Tasks.Utilities;
using Json.Schema;

namespace BeatSaberModdingTools.Tasks.Models
{
    /// <summary>
    /// Models a BSIPA manifest file.
    /// </summary>
    internal record BsipaManifest
    {
        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true
        };

        private static readonly JsonSchema ManifestSchema = JsonSchema.FromText(ReadManifestSchema());

        /// <summary>
        /// URL for the JSON schema.
        /// </summary>
        public const string SchemaUrl = @"https://raw.githubusercontent.com/bsmg/BSIPA-MetadataFileSchema/master/Schema.json";

        /// <summary>
        /// JSON schema.
        /// </summary>
        [JsonPropertyName("$schema")]
        public string Schema { get; set; } = SchemaUrl;

        /// <summary>
        /// modsaber id
        /// </summary>
        [JsonPropertyName("id")]
        public string Id { get; set; }

        /// <summary>
        /// plugin name
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }

        /// <summary>
        /// plugin author
        /// </summary>
        [JsonPropertyName("author")]
        public string Author { get; set; }

        /// <summary>
        /// plugin version
        /// </summary>
        [JsonPropertyName("version")]
        public string Version { get; set; }

        /// <summary>
        /// plugin description
        /// </summary>
        [JsonPropertyName("description")]
        public string Description { get; set; }

        /// <summary>
        /// compatible game version
        /// </summary>
        [JsonPropertyName("gameVersion")]
        public string GameVersion { get; set; }

        /// <summary>
        /// the icon to represent the plugin, as a PNG
        /// </summary>
        [JsonPropertyName("icon")]
        public string Icon { get; set; }

        /// <summary>
        /// Links associated with the mod.
        /// </summary>
        [JsonPropertyName("links")]
        public LinkCollection Links { get; set; }

        /// <summary>
        /// Link to the project's home page.
        /// </summary>
        [JsonIgnore]
        public string ProjectHome
        {
            get => Links?.ProjectHome;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    (Links ??= new LinkCollection()).ProjectHome = value;
            }
        }

        /// <summary>
        /// Link to the project's source repository.
        /// </summary>
        [JsonIgnore]
        public string ProjectSource
        {
            get => Links?.ProjectSource;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    (Links ??= new LinkCollection()).ProjectSource = value;
            }
        }

        /// <summary>
        /// Link to the author's donation page.
        /// </summary>
        [JsonIgnore]
        public string Donate
        {
            get => Links?.Donate;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    (Links ??= new LinkCollection()).Donate = value;
            }
        }

        /// <summary>
        /// A list of files associated with this mod.
        /// </summary>
        [JsonPropertyName("files")]
        public string[] Files { get; set; }

        /// <summary>
        /// Dependencies.
        /// </summary>
        [JsonPropertyName("dependsOn")]
        public Dictionary<string, string> DependsOn { get; set; }

        /// <summary>
        /// Incompatibilities.
        /// </summary>
        [JsonPropertyName("conflictsWith")]
        public Dictionary<string, string> ConflictsWith { get; set; }

        /// <summary>
        /// Plugins to load after this one.
        /// </summary>
        [JsonPropertyName("loadBefore")]
        public string[] LoadBefore { get; set; }

        /// <summary>
        /// Plugins to load before this one.
        /// </summary>
        [JsonPropertyName("loadAfter")]
        public string[] LoadAfter { get; set; }

        /// <summary>
        /// A JSON object to utilize BSIPA's Features architecture.
        /// </summary>
        [JsonPropertyName("features")]
        public JsonObject Features { get; set; }

        /// <summary>
        /// Miscellaneous manifest properties.
        /// </summary>
        [JsonPropertyName("misc")]
        public JsonObject Misc { get; set; }

        /// <summary>
        /// A hint for the loader for where to find the plugin type.
        /// </summary>
        [JsonIgnore]
        public string PluginHint
        {
            get => GetMiscString("plugin-hint");
            set => SetMiscString("plugin-hint", value);
        }

        /// <summary>
        /// Tool that generated the manifest.
        /// </summary>
        [JsonIgnore]
        public string GeneratedBy
        {
            get => GetMiscString("generated-by");
            set => SetMiscString("generated-by", value);
        }

        /// <summary>
        /// Convert the <see cref="BsipaManifest"/> to a JSON string.
        /// </summary>
        public string ToJson()
        {
            return JsonSerializer.Serialize(this, SerializerOptions);
        }

        /// <summary>
        /// Throws an exception if the <see cref="BsipaManifest"/> is not valid.
        /// </summary>
        /// <exception cref="ManifestValidationException"/>
        public void Validate()
        {
            using (JsonDocument manifest = JsonDocument.Parse(ToJson()))
            {
                EvaluationResults results = ManifestSchema.Evaluate(manifest.RootElement, new EvaluationOptions
                {
                    OutputFormat = OutputFormat.List
                });

                if (!results.IsValid)
                {
                    string[] errors = GetValidationErrors(results).ToArray();
                    string message = "Manifest does not conform to the BSIPA metadata schema:" +
                        Environment.NewLine + string.Join(Environment.NewLine, errors);
                    throw new ManifestValidationException(message, errors);
                }
            }
        }

        /// <summary>
        /// Gets the description string.
        /// </summary>
        public string GetDescription()
        {
            return string.IsNullOrWhiteSpace(Description) ? null : Description;
        }

        private static string ReadManifestSchema()
        {
            using (Stream stream = typeof(BsipaManifest).Assembly.GetManifestResourceStream(
                "BeatSaberModdingTools.Tasks.Schemas.BsipaManifest.schema.json"))
            {
                if (stream == null)
                    throw new InvalidOperationException("The BSIPA metadata schema resource could not be loaded.");

                using (StreamReader reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
        }

        private static IEnumerable<string> GetValidationErrors(EvaluationResults results)
        {
            string[] detailErrors = results.Details?
                .SelectMany(GetValidationErrors)
                .ToArray() ?? Array.Empty<string>();

            if (detailErrors.Length > 0)
            {
                foreach (string error in detailErrors)
                    yield return error;

                yield break;
            }

            if (results.Errors != null)
            {
                foreach (var error in results.Errors)
                {
                    if (error.Key is "properties" or "patternProperties")
                        continue;

                    yield return $"{results.InstanceLocation}: {error.Value}";
                }
            }
        }

        private string GetMiscString(string propertyName)
        {
            return Misc != null && Misc.TryGetPropertyValue(propertyName, out JsonNode value)
                ? value?.GetValue<string>()
                : null;
        }

        private void SetMiscString(string propertyName, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            Misc ??= new JsonObject();
            Misc[propertyName] = value;
        }

        /// <summary>
        /// Collection of links available on a BSIPA manifest.
        /// </summary>
        internal record LinkCollection
        {
            /// <summary>
            /// Gets or sets the donation link.
            /// </summary>
            [JsonPropertyName("donate")]
            public string Donate { get; set; }

            /// <summary>
            /// Gets or sets the project home.
            /// </summary>
            [JsonPropertyName("project-home")]
            public string ProjectHome { get; set; }

            /// <summary>
            /// Gets or sets the project source.
            /// </summary>
            [JsonPropertyName("project-source")]
            public string ProjectSource { get; set; }
        }
    }
}
