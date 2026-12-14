using System;
using System.Collections.Generic;
using System.Linq;

namespace BeatSaberModdingTools.Tasks.Utilities
{
    /// <summary>
    /// Thrown when BsipaManifest validation fails.
    /// </summary>
    internal class ManifestValidationException : Exception
    {
        /// <summary>
        /// Names of properties that failed validation.
        /// </summary>
        public string[] InvalidProperties { get; }
        /// <summary>
        /// Creates a new <see cref="ManifestValidationException"/>.
        /// </summary>
        /// <param name="message"></param>
        public ManifestValidationException(string message)
            : base(message)
        {

        }
        /// <summary>
        /// Creates a new <see cref="ManifestValidationException"/>.
        /// </summary>
        public ManifestValidationException(string message, IEnumerable<string> invalidProperties)
            : base(message)
        {
            InvalidProperties = invalidProperties?.ToArray() ?? Array.Empty<string>();
        }
    }

}
