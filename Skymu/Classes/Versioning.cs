/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/legal/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using HarfBuzzSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Skymu.Versioning {
    public class BuildInfo {
        // TODO/
        // I made big edits, i kept BetaNumber instead of merging it with Patch because i don't want to change that too much, feel free to merge that or to do a BuildType enum or to delete this message . - SK

        /// <summary>
        /// The major release version, reserved for major releases, not especially major changes.<br/>Everything under 1.0.0 should be considered as still WIP.
        /// </summary>
        /// <remarks>A major release, once released (like 1.0.0 or 2.0.0), need to be fully tested and completed.</remarks>
        public int Major { get; private set; }
        /// <summary>
        /// The update version, increasing it mean that new content or significant changes were made.
        /// </summary>
        /// <remarks>An update increase can break compatibility with older plugins as an update can edit the API or other aspects of the software.</remarks>
        public int Update { get; private set; }
        /// <summary>
        /// The revision counter, a revision is usually small changes, can be a minor feature, a significant bug fix, or new API stuff (without removal), or adding experimental stuff not available by default.
        /// </summary>
        /// <remarks>A new revision should not be able to break old plugins, a plugin for 1.7.0 should work in 1.7.10 for example.</remarks>
        public int Revision { get; private set; }
        /// <summary>
        /// The patch counter, basically, a patch is a bug fix, like, a button don't work, you do a patch, messages aren't displayed correctly, do a patch.
        /// </summary>
        /// <remarks>A patch should not be able to break old plugins just like a revision, a patch is basically bug fixes, or maybe adding very minor details.
        /// <br/>(Patch is replaced by beta number on beta releases or release candidates.)</remarks>
        public int Patch { get; private set; }
        /// <summary>
        /// Basically the Update name.
        /// </summary>
        public string UpdateName { get; private set; }
        /// <summary>
        /// Basically the Revision name.
        /// </summary>
        public string RevisionName { get; private set; }
        /// <summary>
        /// This mean the version isn't ready yet, basically a snapshot, you can release several betas before making the release to try new features even if unfinished.
        /// </summary>
        public bool IsBeta { get; private set; }
        /// <summary>
        /// A bit like beta, but when all new features are finished and bugs are fixed, a RC mean it's basically finished, but it need more testing to be sure.<br/>
        /// Useful when you add a lot of stuff or a big thing, you don't want to make day 1 patches on release because it's not working, right ?
        /// </summary>
        public bool IsReleaseCandidate { get; private set; }
        /// <summary>
        /// You can release multiple betas before a version, like 1.0.0b, 1.0.0b1, 1.0.0b2, etc, so, this count what is after the b (or after the : in old versions).
        /// </summary>
        /// <remarks>Can also be used by release candidates.</remarks>
        public int BetaNumber { get; private set; }


        public BuildInfo(int major, int update, int revision, int patch, string update_name, string revision_name, bool is_beta = false, bool is_rc = false, int beta_number = 0) {
            Major = major;
            Update = update;
            Revision = revision;
            Patch = patch;
            UpdateName = update_name;
            RevisionName = revision_name;
            IsBeta = is_beta;
            IsReleaseCandidate = is_rc;
            BetaNumber = beta_number;
        }
        public BuildInfo(string tag, string major_name, string minor_name) {
            UpdateName = major_name;
            RevisionName = minor_name;
            if (tag is null || tag == "") { return; }

            // Short tags are still supported, but goes into the legacy parser instead, that's why the split is here.
            if (tag.StartsWith('v') || tag.StartsWith('b') || tag.Contains(':') || tag.Split('.').Count() < 3) {
                try {
                    ParseLegacyVersion(tag); return;
                } catch(Exception ex) {
                    Universal.ShowMessage($"Can't parse the following version info... MAJOR_NAME: {major_name} MINOR_NAME: {minor_name} VERSION: {tag} {Environment.NewLine}ERR: {ex.ToString()}", "Versioning BuildInfo Legacy Parser Error", Forms.SkinnedWindow.IconType.Error);
                }
            }

            try {
                ParseVersion(tag);
            } catch(Exception ex) {
                Universal.ShowMessage($"Can't parse the following version info... MAJOR_NAME: {major_name} MINOR_NAME: {minor_name} VERSION: {tag} {Environment.NewLine}ERR: {ex.ToString()}", "Versioning BuildInfo Parser Error", Forms.SkinnedWindow.IconType.Error);
            }
        }

        /// <summary>
        /// FORMAT/<br/>
        /// M.U.R : Normal version, like 1.7.10.<br/>
        /// M.U.R-P : Patched normal version, like 1.7.10-1.<br/>
        /// M.U.RbBN : Beta version, like 1.7.10b1 for the second beta of 1.7.10.<br/>
        /// M.U.Rb : Beta version, like 1.7.10b, same as 1.7.10b0, so, first release of a beta.<br/>
        /// M.U.RrcBN : Release candidate version, like 1.7.10rc4 for the 5th release candidate.<br/>
        /// M.U.Rrc : RC version, like 1.7.10rc, this mean the first release candidate of 1.7.10.
        /// </summary>
        /// <remarks>NOTE : A release candidate is recommended for big releases, but it's optional, it basically mean that the version is finished, but need more testing.<br/>
        /// Also, the release candidate ID is stored in BetaNumber, after all, a RC is like a beta but finished that need testing.<br/><br/>
        /// EXAMPLE : 0.19.4 -> 1.0.0b -> 1.0.0b1 -> 1.0.0b2 -> 1.0.0rc -> 1.0.0rc1 -> 1.0.0 -> 1.0.1b -> [...]</remarks>
        public void ParseVersion(string version) {
            string[] parts = version.Split(['.', '-', 'b', 'r']);
            Major = Int32.Parse(parts[0]);
            Update = Int32.Parse(parts[1]);
            Revision = Int32.Parse(parts[2]);

            if(parts.Length == 4) {
                if(version.Contains('-')) {
                    Patch = Int32.Parse(parts[3]);
                    return;
                }
                if(parts[3].StartsWith('c')) { parts[3] = parts[3].Substring(1); IsReleaseCandidate = true; } else { IsBeta = true; }
                if(parts[3] != "") { BetaNumber = Int32.Parse(parts[3]); }
            }
        }

        /// <summary>
        /// For versions prior to to November 26 2026.
        /// </summary>
        /// <remarks>NEW MAPPING : Major = Major; Minor = Update; Patch = Revision; BetaNumber = BetaNumber<br/>
        /// v1.2.3 -> 1.2.3 / b1.2.3:4 -> 1.2.3b4 / b1.2.3 -> 1.2.3b</remarks>
        public void ParseLegacyVersion(string tag) {
            // b1.2.3 or b1.2.3:1
            if(tag.StartsWith("b")) {
                IsBeta = true;
                // b1.2.3:1
                if(tag.Contains(":")) {
                    int idx = tag.IndexOf(':');
                    BetaNumber = Int32.Parse(tag.Substring(idx + 1));
                    // b1.2.3:1 -> b1.2.3
                    tag = tag.Substring(0, idx);
                }
                // b1.2.3
                else BetaNumber = 0;
            }
            // v1.2.3 or 1.2.3
            else IsBeta = false;

            // v1.2.3 or b1.2.3 -> 1.2.3
            if(tag.StartsWith("b") || tag.StartsWith("v")) tag = tag.Substring(1);

            // 1.2.3 -> 1, 2, 3
            string[] versionNumbers = tag.Split('.');
            Major = Int32.Parse(versionNumbers[0]);
            if(versionNumbers.Length > 1) Update = Int32.Parse(versionNumbers[1]);
            else Update = 0;
            if(versionNumbers.Length > 2) Revision = Int32.Parse(versionNumbers[2]);
            else Revision = 0;
        }

        public string GetVersionString() {
            string version = $"{Major}.{Update}.{Revision}";
            if(IsBeta) { version += "b"; } else if(IsReleaseCandidate) { version += "rc"; } else if(Patch != 0) { version += $"-{Patch}"; return version; }

            if(BetaNumber != 0) { version += BetaNumber; }

            return version;
        }

        /// <summary>
        /// For versions prior to to November 26 2026.<br/>
        /// This can be used for conversion, also, use decoration please for beta versions.
        /// </summary>
        /// <remarks>NEW MAPPING : Major = Major; Minor = Update; Patch = Revision; BetaNumber = BetaNumber<br/>
        /// v1.2.3 -> 1.2.3 / b1.2.3:4 -> 1.2.3b4 / b1.2.3 -> 1.2.3b<br/>
        /// This doesn't support RC versions to not break old parsers by adding an rc prefix.</remarks>
        public string GetLegacyVersionString(bool use_decoration = true) {
            string version = string.Empty;
            string suffix = string.Empty;
            if(use_decoration) {
                if(IsBeta) { version += "b"; suffix = ":" + BetaNumber; } else version += "v";
            }
            return version + Major + "." + Update + "." + Revision + suffix;
        }

        public string GetCodeName() {
            return UpdateName + " " + RevisionName;
        }

        public bool IsNewerThan(BuildInfo other) {
            if(other == null) return true;

            if(Major != other.Major) return Major > other.Major;
            if(Update != other.Update) return Update > other.Update;
            if(Revision != other.Revision) return Revision > other.Revision;
            if(Patch != other.Patch) return Patch > other.Patch;

            // same major.update.revision.patch: a release is newer than any beta of it
            if(IsBeta != other.IsBeta) return !IsBeta;

            // same major.update.revision.patch: a release is newer than any release candidate of it
            if(IsReleaseCandidate != other.IsReleaseCandidate) return !IsReleaseCandidate;

            // both betas or rcs: higher beta number is newer
            if(IsBeta || IsReleaseCandidate) return BetaNumber > other.BetaNumber;

            // both releases with identical versions
            return false;
        }
    }

    public static class VersionTools {
        private static readonly Regex LegacyValidBuildPattern = new Regex(@"^(?<prefix>[vb]?)(?<nums>[0-9]+(?:\.[0-9]+){0,2})(?::(?<beta>[0-9]+))?\z", RegexOptions.Compiled);

        // Yes it could be a single regex but it's less funny .
        public static bool Validate(string version, bool enableLegacy = true) {
            if (version is null || version == "") { return false; }
            
            // LEGACY CHECK
            if (enableLegacy && (version.StartsWith('v') || version.StartsWith('b') || version.Contains(':')) || version.Split('.').Count() < 3) {
                return ValidateLegacy(version);
            }


            string[] parts2 = version.Split(['-', 'b', 'r']);
            string[] parts = parts2.First().Split(['.']);

            if(parts.Length != 3) { return false; }
            if(parts2.Length >= 1) {
                parts = parts.Concat(parts2.Skip(1)).ToArray(); // To check if the 2 first separators are '.' .
            }

            int T;
            bool Major = Int32.TryParse(parts[0], out T);
            bool Update = Int32.TryParse(parts[1], out T);
            bool Revision = Int32.TryParse(parts[2], out T);
            bool IsEndingValid = false;

            if(parts.Length == 4) {
                if(version.Contains('-')) {
                    IsEndingValid = true;
                    if(!Int32.TryParse(parts[3], out T)) { return false; }
                } else {
                    if(version.Contains('b')) { IsEndingValid = true; }
                    if(version.Contains("rc")) { parts[3] = parts[3].Substring(1); IsEndingValid = true; }
                    if(parts[3] != "") { if(!Int32.TryParse(parts[3], out T)) { return false; } }
                }
            } else { IsEndingValid = true; }

            if(Major && Update && Revision && IsEndingValid) { return true; } // Feel free to edit this to add logging to see what is wrong .

            return false;
        }

        public static bool ValidateLegacy(string version) {
            if(string.IsNullOrEmpty(version))
                return false;

            Match m = LegacyValidBuildPattern.Match(version);
            if(!m.Success)
                return false;

            if(m.Groups["beta"].Success && m.Groups["prefix"].Value != "b")
                return false;

            int value;
            foreach(string part in m.Groups["nums"].Value.Split('.')) {
                if(!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    return false;
            }
            if(m.Groups["beta"].Success &&
                !int.TryParse(m.Groups["beta"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                return false;

            return true;
        }
    }
}
