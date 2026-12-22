using System.Text.Json.Serialization;

namespace RPGGame.Config
{
    /// <summary>
    /// Local-only active audio and balance patch selection (<c>GameData/PatchProfile.json</c>).
    /// Shared balance patch files live in git under <c>GameData/Patches/Balance/</c>; personal experiments go in <c>local/</c>.
    /// Gameplay/UI prefs and audio bus volume live in gitignored <c>GeneralSettings.json</c>.
    /// First-run active names come from tracked <see cref="ShippedPatchDefaults"/> (not this file).
    /// </summary>
    public sealed class PatchProfile
    {
        public const string DefaultPatchName = "default";

        /// <summary>Legacy field; ignored at runtime — game settings always use <see cref="DefaultPatchName"/>.</summary>
        [JsonPropertyName("activeGameSettingsPatch")]
        public string ActiveGameSettingsPatch { get; set; } = DefaultPatchName;

        [JsonPropertyName("activeAudioPatch")]
        public string ActiveAudioPatch { get; set; } = DefaultPatchName;

        [JsonPropertyName("activeBalancePatch")]
        public string ActiveBalancePatch { get; set; } = DefaultPatchName;

        /// <summary>
        /// The shipped balance default this profile follows (2026-12-22). Same as <see cref="ActiveBalancePatch"/> = the
        /// player never picked one, so the next shipped default replaces it. Blank, or a different name (a tool edited the
        /// active patch) = the player's own pick, which stays. Null = a profile from before this field.
        /// </summary>
        [JsonPropertyName("followedBalancePatch")]
        public string? FollowedBalancePatch { get; set; }

        /// <summary>Audio and balance patch selection is player-local; game settings always use the repo default.</summary>
        public string GetActivePatchName(PatchCategory category) => category switch
        {
            PatchCategory.Audio => ActiveAudioPatch,
            PatchCategory.Balance => ActiveBalancePatch,
            _ => DefaultPatchName
        };

        public void SetActivePatchName(PatchCategory category, string patchName)
        {
            switch (category)
            {
                case PatchCategory.Audio:
                    ActiveAudioPatch = patchName;
                    break;
                case PatchCategory.Balance:
                    ActiveBalancePatch = patchName;
                    break;
            }
        }

        /// <summary>True when the player may choose among multiple patch files for this category.</summary>
        public static bool IsPlayerLocalCategory(PatchCategory category) =>
            category is PatchCategory.Audio or PatchCategory.Balance;
    }
}
