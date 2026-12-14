using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using BeatSaberModdingTools.Tasks;
using BeatSaberModdingTools.Tasks.Models;
using BeatSaberModdingTools.Tasks.Utilities;
using BeatSaberModdingTools.Tasks.Utilities.Mock;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BSMTTasks_UnitTests
{
    [TestClass]
    public class GenerateManifest_Tests
    {
        public static readonly string OutputPath = Path.Combine("Output", "GenerateManifests");

        [TestMethod]
        public void Valid_FullyGenerated_DependsOnArray()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(Valid_FullyGenerated_DependsOnArray) + ".json");
            var task = new GenerateManifest()
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description of a test plugin.",
                DependsOn = 
                    MockTaskItem.FromDictString("DependsOn", "BSIPA|^4.3.0", "TestDepend1|^2.0.1", "TestDepend2|^1.0.0" ),
                TargetPath = targetPath
            };
            Assert.IsTrue(task.Execute());
            BsipaManifest manifest = JsonSerializer.Deserialize<BsipaManifest>(File.ReadAllText(targetPath));
            TestManifest(task, manifest);
        }

        [TestMethod]
        public void Valid_FullyGenerated_FilesStr()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(Valid_FullyGenerated_FilesStr) + ".json");
            var task = new GenerateManifest()
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description of a test plugin.",
                Files = new string[] { "Libs/TestLib1.dll;Libs/TestLib2.dll" },
                TargetPath = targetPath
            };
            Assert.IsTrue(task.Execute());
            BsipaManifest manifest = JsonSerializer.Deserialize<BsipaManifest>(File.ReadAllText(targetPath));
            TestManifest(task, manifest);
        }

        [TestMethod]
        public void Valid_FullyGenerated_FilesAry()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(Valid_FullyGenerated_FilesAry) + ".json");
            var task = new GenerateManifest()
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description of a test plugin.",
                DependsOn =
                    MockTaskItem.FromDictString("DependsOn", "BSIPA|^4.3.0", "TestDepend1|^2.0.1", "TestDepend2|^1.0.0"),
                ConflictsWith =
                    MockTaskItem.FromDictString("ConflictsWith", "TestConflict1|^2.0.1", "TestConflict2|^1.0.0"),
                Files = new string[] { "Libs/TestLib1.dll", "Libs/TestLib2.dll" },
                Donate = "http://donate.com",
                ProjectHome = "http://project.home",
                ProjectSource = "http://project.source",
                PluginHint = "Namespace.Plugin.Type",
                TargetPath = targetPath
            };
            Assert.IsTrue(task.Execute());
            BsipaManifest manifest = JsonSerializer.Deserialize<BsipaManifest>(File.ReadAllText(targetPath));
            TestManifest(task, manifest);
            Assert.AreEqual(task.Donate, manifest.Donate);
            Assert.AreEqual(task.ProjectHome, manifest.ProjectHome);
            Assert.AreEqual(task.ProjectSource, manifest.ProjectSource);
            Assert.AreEqual(task.PluginHint, manifest.PluginHint);
        }

        [TestMethod]
        public void JsonSerializationTest()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(JsonSerializationTest) + ".json");
            BsipaManifest manifest = new BsipaManifest()
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description of a test plugin."
            };
            manifest.DependsOn = ParseUtil.ParseDictString(new string[] { "TestDepend1|^2.0.1;TestDepend2|^1.0.0" }, "DependsOn");
            manifest.Validate();
            File.WriteAllText(targetPath, manifest.ToJson());
        }

        [TestMethod]
        public void Serialization_RoundTripsManifestProperties()
        {
            var manifest = new BsipaManifest
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                Description = "Manifest description",
                ProjectHome = "https://example.com",
                PluginHint = "Namespace.Plugin.Type",
                Features = JsonNode.Parse("{\"enabled\":true}") as JsonObject
            };

            BsipaManifest result = JsonSerializer.Deserialize<BsipaManifest>(manifest.ToJson());

            Assert.AreEqual(manifest.Id, result.Id);
            Assert.AreEqual(manifest.ProjectHome, result.ProjectHome);
            Assert.AreEqual(manifest.PluginHint, result.PluginHint);
            Assert.IsNotNull(result.Features);
            Assert.IsNull(result.GameVersion);
            StringAssert.Contains(manifest.ToJson(), "\"project-home\"");
            StringAssert.Contains(manifest.ToJson(), "\"plugin-hint\"");
        }

        [TestMethod]
        public void FeaturesMustBeJsonObject()
        {
            var logger = new MockTaskLogger(nameof(GenerateManifest));
            var task = new GenerateManifest
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description",
                Features = "[]",
                Logger = logger
            };

            Assert.IsFalse(task.Execute());
            Assert.IsInstanceOfType<JsonException>(logger.LogEntries[0].Exception);
            StringAssert.Contains(logger.LogEntries[0].Exception.Message, "Features");
        }

        [TestMethod]
        public void MiscMustBeJsonObject()
        {
            var logger = new MockTaskLogger(nameof(GenerateManifest));
            var task = new GenerateManifest
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description",
                Misc = "true",
                Logger = logger
            };

            Assert.IsFalse(task.Execute());
            Assert.IsInstanceOfType<JsonException>(logger.LogEntries[0].Exception);
            StringAssert.Contains(logger.LogEntries[0].Exception.Message, "Misc");
        }

        [TestMethod]
        public void InvalidSchemaValue_ThrowsException()
        {
            var manifest = new BsipaManifest
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "not-a-semver",
                GameVersion = "1.14.0",
                Description = "Description"
            };

            ManifestValidationException exception = Assert.ThrowsExactly<ManifestValidationException>(() => manifest.Validate());

            StringAssert.Contains(exception.Message, "version");
        }

        [TestMethod]
        public void InvalidProperties_ThrowsException()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(InvalidProperties_ThrowsException) + ".json");
            MockTaskLogger logger = new MockTaskLogger(nameof(GenerateManifest));
            var task = new GenerateManifest()
            {
                TargetPath = targetPath,
                Logger = logger
            };
            Assert.IsFalse(task.Execute());
            var logEntry = logger.LogEntries.First();
            var exception = logEntry.Exception as ManifestValidationException;
            Assert.IsNotNull(exception);
            StringAssert.Contains(exception.Message, "BSIPA metadata schema");
            StringAssert.Contains(exception.Message, "gameVersion");
        }

        [TestMethod]
        public void InvalidConflictVersionRangeReportsSpecificSchemaError()
        {
            Directory.CreateDirectory(OutputPath);
            string targetPath = Path.Combine(OutputPath, nameof(InvalidConflictVersionRangeReportsSpecificSchemaError) + ".json");
            var logger = new MockTaskLogger(nameof(GenerateManifest));
            var task = new GenerateManifest
            {
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description",
                ConflictsWith = [new MockTaskItem("Heck", "< 1.8.4 abcdefg")],
                TargetPath = targetPath,
                Logger = logger
            };

            Assert.IsFalse(task.Execute());
            var exception = logger.LogEntries.Single().Exception as ManifestValidationException;
            Assert.IsNotNull(exception);
            Assert.AreEqual(
                "Manifest does not conform to the BSIPA metadata schema:" + Environment.NewLine +
                "/conflictsWith/Heck: The string value is not a match for the indicated regular expression",
                exception.Message);
            Assert.IsFalse(File.Exists(targetPath));
        }

        public void TestManifest(GenerateManifest task, BsipaManifest manifest, int baseDepends = 0, int baseConflicts = 0)
        {
            Assert.AreEqual(task.Id, manifest.Id);
            Assert.AreEqual(task.Name , manifest.Name);
            Assert.AreEqual(task.Author , manifest.Author);
            Assert.AreEqual(task.Version , manifest.Version);
            Assert.AreEqual(task.GameVersion , manifest.GameVersion);
            Assert.AreEqual(task.Description , manifest.Description);
            Assert.AreEqual(task.Icon , manifest.Icon);
            CompareDictionary(ParseUtil.ParseModIds(task.DependsOn, null, "DependsOn"), manifest.DependsOn, baseDepends);
            CompareDictionary(ParseUtil.ParseModIds(task.ConflictsWith, null, "ConflictsWith"), manifest.ConflictsWith, baseConflicts);
            CompareStringArrays(ParseUtil.ParseStringArray(task.Files), manifest.Files, 0);
        }

        public void CompareDictionary(Dictionary<string, string> expected, Dictionary<string, string> actual, int baseEntries)
        {
            if (expected == null)
            {
                Assert.IsNull(actual);
                return;
            }
            Assert.AreEqual(expected.Count + baseEntries, actual.Count);
            foreach (var key in expected.Keys)
            {
                Assert.IsTrue(expected[key] == actual[key]);
            }
        }

        public void CompareStringArrays(string[] expected, string[] actual, int baseEntries)
        {
            if (expected == null)
            {
                Assert.IsNull(actual);
                return;
            }
            else
                Assert.IsNotNull(actual);
            Assert.AreEqual(expected.Length + baseEntries, actual.Length);
            foreach (var exp in expected)
            {
                Assert.IsTrue(actual.Any(e => exp.Equals(e)));
            }
        }
    }
}
