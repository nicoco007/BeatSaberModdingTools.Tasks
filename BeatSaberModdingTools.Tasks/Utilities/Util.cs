using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BeatSaberModdingTools.Tasks.Utilities
{
    /// <summary>
    /// Utility functions shared by various tasks.
    /// </summary>
    public static class Util
    {
        private static readonly Regex SemVerRegex =
            new Regex(
                @"^(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)(?:-(?<prerelease>(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?(?:\+(?<buildmetadata>[0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$",
                RegexOptions.Compiled);

        /// <summary>
        /// Strips any prerelease version label from a SemVer string.
        /// </summary>
        /// <param name="version"></param>
        /// <returns></returns>
        public static string StripVersionLabel(string version)
        {
            MatchCollection allMatches = SemVerRegex.Matches(version);

            if (allMatches.Count <= 0 || !allMatches[0].Success)
            {
                throw new ParsingException($"{version} is not a valid SemVer version string.");
            }

            GroupCollection groups = allMatches[0].Groups;
            return $"{groups["major"]}.{groups["minor"]}.{groups["patch"]}";
        }

    }
}
