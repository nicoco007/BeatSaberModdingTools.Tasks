using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BeatSaberModdingTools.Tasks.Tests.EndToEnd
{
    [TestClass]
    public static class PackageFeed
    {
        public const string PackageId = "nicoco007.BeatSaberModdingTools.Tasks";
        public const string SourcePackageId = "BSMT.TestSourcePackage";

        private static readonly Lazy<string> _root = new(Create);

        public static string FeedDirectory => Path.Combine(_root.Value, "feed");

        // Isolated from the global packages folder since that could contain an older build with the same version.
        public static string PackagesDirectory => Path.Combine(_root.Value, "packages");

        public static string PackageVersion { get; } = typeof(GenerateManifest).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion.Split('+')[0];

        public static string GetMetadata(string key) => typeof(PackageFeed).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value;

        [AssemblyCleanup]
        public static void Cleanup()
        {
            if (_root.IsValueCreated)
                TestProject.DeleteDirectory(_root.Value);
        }

        private static string Create()
        {
            string root = Directory.CreateTempSubdirectory("bsmt-feed-").FullName;
            string feed = Directory.CreateDirectory(Path.Combine(root, "feed")).FullName;

            // The package is created when the tasks project is built (GeneratePackageOnBuild).
            string packageName = $"{PackageId}.{PackageVersion}.nupkg";
            File.Copy(Path.Combine(GetMetadata("PackageDirectory"), packageName), Path.Combine(feed, packageName));

            CreateSourcePackage(Path.Combine(feed, $"{SourcePackageId}.1.0.0.nupkg"));
            return root;
        }

        private static void CreateSourcePackage(string path)
        {
            using ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create);
            AddEntry(archive, $"{SourcePackageId}.nuspec", $"""
                <package>
                  <metadata>
                    <id>{SourcePackageId}</id>
                    <version>1.0.0</version>
                    <authors>Test</authors>
                    <description>Test</description>
                    <contentFiles>
                      <files include="cs/any/FromPackage.cs" buildAction="Compile" />
                    </contentFiles>
                  </metadata>
                </package>
                """);
            AddEntry(archive, "contentFiles/cs/any/FromPackage.cs", "internal class FromPackage { public int Get() { return 1; } }");
        }

        private static void AddEntry(ZipArchive archive, string name, string content)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(content);
        }
    }
}