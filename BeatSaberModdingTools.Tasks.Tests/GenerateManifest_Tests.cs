using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BeatSaberModdingTools.Tasks;
using BeatSaberModdingTools.Tasks.Models;
using BeatSaberModdingTools.Tasks.Utilities;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BSMTTasks_UnitTests
{
    [TestClass]
    public class GenerateManifest_Tests
    {
        public static readonly string OutputPath = Path.Combine("Output", "GenerateManifests");

        [TestMethod]
        public void Execute_WritesAllInputsAndOutputs()
        {
            string targetPath = Path.Combine(OutputPath, "nested", "manifest.json");
            var task = CreateValidTask(targetPath);
            task.Version = "1.2.3-beta.1+build.5";
            task.Icon = "icon.png";
            task.DependsOn = [new TaskItem("BSIPA", new Dictionary<string, string> { ["Version"] = "^4.3.0" })];
            task.ConflictsWith = [new TaskItem("OtherMod", new Dictionary<string, string> { ["Version"] = "=1.0.0" })];
            task.Files = ["mod.dll", "Libs/library.dll"];
            task.LoadBefore = ["FirstMod"];
            task.LoadAfter = ["LastMod"];
            task.ProjectHome = "https://example.com/home";
            task.ProjectSource = "https://example.com/source";
            task.Donate = "https://example.com/donate";
            task.Features = "{\"Feature\":{}}";
            task.Misc = "{\"custom\":\"value\"}";
            task.PluginHint = "Namespace.Plugin";

            Assert.IsTrue(task.Execute());
            BsipaManifest manifest = JsonSerializer.Deserialize<BsipaManifest>(File.ReadAllText(targetPath));

            Assert.AreEqual("TestPlugin", manifest.Id);
            Assert.AreEqual("Test Plugin", manifest.Name);
            Assert.AreEqual("Zingabopp", manifest.Author);
            Assert.AreEqual("1.2.3-beta.1+build.5", manifest.Version);
            Assert.AreEqual("1.14.0", manifest.GameVersion);
            Assert.AreEqual("Description", manifest.Description);
            Assert.AreEqual("icon.png", manifest.Icon);
            Assert.AreEqual("^4.3.0", manifest.DependsOn["BSIPA"]);
            Assert.AreEqual("=1.0.0", manifest.ConflictsWith["OtherMod"]);
            CollectionAssert.AreEqual((string[])["mod.dll", "Libs/library.dll"], manifest.Files);
            CollectionAssert.AreEqual((string[])["FirstMod"], manifest.LoadBefore);
            CollectionAssert.AreEqual((string[])["LastMod"], manifest.LoadAfter);
            Assert.AreEqual("https://example.com/home", manifest.ProjectHome);
            Assert.AreEqual("https://example.com/source", manifest.ProjectSource);
            Assert.AreEqual("https://example.com/donate", manifest.Donate);
            Assert.IsNotNull(manifest.Features["Feature"]);
            Assert.AreEqual("value", manifest.Misc["custom"].GetValue<string>());
            Assert.AreEqual("Namespace.Plugin", manifest.PluginHint);
            Assert.IsTrue(manifest.GeneratedBy.StartsWith("BSMT.Tasks/", StringComparison.Ordinal));
            Assert.AreEqual("1.14.0", task.GameVersion);
            Assert.IsTrue(File.Exists(targetPath));
        }

        [TestMethod]
        public void ParseModVersionRangeCollectionParsesValidItems()
        {
            Dictionary<string, string> dependencies = ParseUtil.ParseModVersionRangeCollection(
                [new TaskItem("BSIPA", new Dictionary<string, string> { ["Version"] = "^4.3.0" })], "DependsOn");

            Assert.AreEqual(1, dependencies.Count);
            Assert.AreEqual("^4.3.0", dependencies["BSIPA"]);
            Assert.IsNull(ParseUtil.ParseModVersionRangeCollection(null, "DependsOn"));
            Assert.IsNull(ParseUtil.ParseModVersionRangeCollection([], "DependsOn"));
        }

        [TestMethod]
        public void ParseModVersionRangeCollectionRejectsNullItems()
        {
            ManifestValidationException exception = Assert.ThrowsExactly<ManifestValidationException>(() =>
                ParseUtil.ParseModVersionRangeCollection([null], "DependsOn"));

            StringAssert.Contains(exception.Message, "DependsOn");
            StringAssert.Contains(exception.Message, "null");
        }

        [TestMethod]
        public void ParseModVersionRangeCollectionRejectsItemsWithoutVersion()
        {
            ManifestValidationException exception = Assert.ThrowsExactly<ManifestValidationException>(() =>
                ParseUtil.ParseModVersionRangeCollection(
                    [new TaskItem("MissingVersion")], "DependsOn"));

            StringAssert.Contains(exception.Message, "DependsOn");
            StringAssert.Contains(exception.Message, "MissingVersion");
        }

        [TestMethod]
        [DataRow("Features", "[]", "Features")]
        [DataRow("Misc", "true", "Misc")]
        [DataRow("Features", "{", "")]
        public void JsonObjectInputsRejectInvalidJson(string property, string value, string expectedMessage)
        {
            string targetPath = Path.Combine(OutputPath, nameof(JsonObjectInputsRejectInvalidJson) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Features")
                task.Features = value;
            else
                task.Misc = value;

            Assert.IsFalse(task.Execute());
            string errorMessage = buildEngine.Errors.Single().Message;
            if (!string.IsNullOrEmpty(expectedMessage))
                StringAssert.Contains(errorMessage, expectedMessage);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("Id")]
        [DataRow("Version")]
        public void SchemaInvalidInputsFail(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(SchemaInvalidInputsFail) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Id")
                task.Id = null;
            else
                task.Version = "not-a-semver";

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, "BSIPA metadata schema");
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("Files")]
        [DataRow("LoadBefore")]
        [DataRow("LoadAfter")]
        public void StringCollectionsRejectNullOrEmptyEntries(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(StringCollectionsRejectNullOrEmptyEntries) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Files")
                task.Files = ["mod.dll", " "];
            else if (property == "LoadBefore")
                task.LoadBefore = [null];
            else
                task.LoadAfter = [""];

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, property);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("DependsOn")]
        [DataRow("ConflictsWith")]
        public void ModVersionItemsRequireVersions(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(ModVersionItemsRequireVersions) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "DependsOn")
                task.DependsOn = [new TaskItem("MissingVersion")];
            else
                task.ConflictsWith = [new TaskItem("MissingVersion")];

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, property);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        public void InvalidConflictVersionRangeReportsSpecificSchemaError()
        {
            string targetPath = Path.Combine(OutputPath, nameof(InvalidConflictVersionRangeReportsSpecificSchemaError) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            task.ConflictsWith = [new TaskItem("Heck", new Dictionary<string, string> { ["Version"] = "< 1.8.4 abcdefg" })];

            Assert.IsFalse(task.Execute());
            Assert.AreEqual(
                "Manifest does not conform to the BSIPA metadata schema:" + Environment.NewLine +
                "/conflictsWith/Heck: The string value is not a match for the indicated regular expression",
                buildEngine.Errors.Single().Message);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        public void ExecuteUsesManifestJsonWhenTargetPathIsMissing()
        {
            string previousDirectory = Directory.GetCurrentDirectory();
            string tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                Directory.SetCurrentDirectory(tempDirectory);
                var task = CreateValidTask(null);

                Assert.IsTrue(task.Execute());
                Assert.AreEqual("manifest.json", task.TargetPath);
                Assert.IsTrue(File.Exists(task.TargetPath));
                BsipaManifest manifest = JsonSerializer.Deserialize<BsipaManifest>(File.ReadAllText(task.TargetPath));
                Assert.IsNull(manifest.Icon);
                Assert.IsNull(manifest.DependsOn);
                Assert.IsNull(manifest.ConflictsWith);
                Assert.IsNull(manifest.Files);
                Assert.IsNull(manifest.LoadBefore);
                Assert.IsNull(manifest.LoadAfter);
                Assert.IsNull(manifest.Links);
                Assert.IsNull(manifest.Features);
                Assert.IsNull(manifest.PluginHint);
                Assert.IsNotNull(manifest.GeneratedBy);
            }
            finally
            {
                Directory.SetCurrentDirectory(previousDirectory);
                Directory.Delete(tempDirectory, true);
            }
        }

        [TestMethod]
        public void ExecuteLogsWriteFailures()
        {
            Directory.CreateDirectory(OutputPath);
            string blockingFile = Path.Combine(OutputPath, nameof(ExecuteLogsWriteFailures));
            File.WriteAllText(blockingFile, "not a directory");
            try
            {
                var buildEngine = new TestBuildEngine();
                var task = CreateValidTask(Path.Combine(blockingFile, "manifest.json"), buildEngine);

                Assert.IsFalse(task.Execute());
                StringAssert.Contains(buildEngine.Errors.Single().Message, "Failed to write manifest");
            }
            finally
            {
                File.Delete(blockingFile);
            }
        }

        private static GenerateManifest CreateValidTask(string targetPath, TestBuildEngine buildEngine = null)
        {
            return new GenerateManifest
            {
                BuildEngine = buildEngine ?? new TestBuildEngine(),
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description",
                TargetPath = targetPath
            };
        }

        private sealed class TestBuildEngine : IBuildEngine
        {
            public List<BuildErrorEventArgs> Errors { get; } = new List<BuildErrorEventArgs>();

            public bool ContinueOnError => false;
            public int LineNumberOfTaskNode => 0;
            public int ColumnNumberOfTaskNode => 0;
            public string ProjectFileOfTaskNode => string.Empty;

            public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);
            public void LogWarningEvent(BuildWarningEventArgs e) { }
            public void LogMessageEvent(BuildMessageEventArgs e) { }
            public void LogCustomEvent(CustomBuildEventArgs e) { }

            public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs)
                => throw new NotSupportedException();
        }
    }
}
