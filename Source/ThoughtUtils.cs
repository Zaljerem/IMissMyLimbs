using System;
using RimWorld;
using Verse;

internal static class ThoughtUtils
{
    private const string Prefix = "IMissMyLimb_";
    private static readonly LimbGroup[] Groups = Enum.GetValues<LimbGroup>();
    private static readonly ReplacementTier[] Tiers = Enum.GetValues<ReplacementTier>();

    // Def names are kept stable so memories in existing saves still resolve.
    private static readonly (string Single, string Multiple)[] LossThoughts =
    {
        ("ColonistLostFingerToe", "ColonistLostMultipleFingersToes"),
        ("ColonistLostArm", "ColonistLostBothArms"),
        ("ColonistLostLeg", "ColonistLostBothLegs")
    };

    internal static MemoryThoughtHandler GetMemories(Pawn pawn)
    {
        return pawn?.RaceProps?.Humanlike == true && !pawn.Dead
            ? pawn.needs?.mood?.thoughts?.memories
            : null;
    }

    internal static void Reconcile(MemoryThoughtHandler memories, LimbGroup? newLoss = null,
        Hediff_AddedPart newReplacement = null)
    {
        var replacementGroup = CommonUtils.GetGroup(newReplacement?.Part);
        if (newLoss == null && replacementGroup == null &&
            !memories.Memories.Exists(memory => memory.def?.defName.StartsWith(Prefix + "Colonist", StringComparison.Ordinal) == true))
            return;

        var hediffSet = memories.pawn.health.hediffSet;
        var replacementTier = newReplacement == null ? ReplacementTier.Prosthetic : CommonUtils.GetTier(newReplacement);
        Span<int> missingCounts = stackalloc int[Groups.Length];
        Span<int> replacementCounts = stackalloc int[Groups.Length * Tiers.Length];
        missingCounts.Clear();
        replacementCounts.Clear();

        foreach (var missing in hediffSet.GetMissingPartsCommonAncestors())
        {
            if (CommonUtils.GetGroup(missing.Part) is { } group)
                missingCounts[(int)group]++;
        }
        foreach (var hediff in hediffSet.hediffs)
        {
            if (hediff is Hediff_AddedPart added && CommonUtils.GetGroup(added.Part) is { } group &&
                !hediffSet.PartIsMissing(added.Part) && !hediffSet.AncestorHasDirectlyAddedParts(added.Part))
            {
                var tier = DigitTier(group, CommonUtils.GetTier(added));
                replacementCounts[(int)group * Tiers.Length + (int)tier]++;
            }
        }

        foreach (var group in Groups)
        {
            var (single, multiple) = LossThoughts[(int)group];
            MatchCount(memories, single, multiple, missingCounts[(int)group],
                gain: newLoss == group, applyIdeology: false);

            foreach (var tier in Tiers)
            {
                if (group == LimbGroup.Digits && tier == ReplacementTier.Bionic)
                    continue; // The digit definitions share a single tier for bionic and basic parts.

                int replacementCount = replacementCounts[(int)group * Tiers.Length + (int)tier];
                (single, multiple) = ReplacementThoughts(group, tier);
                MatchCount(memories, single, multiple, replacementCount,
                    gain: group == replacementGroup && tier == DigitTier(group, replacementTier), applyIdeology: true);
            }
        }
    }

    private static ReplacementTier DigitTier(LimbGroup group, ReplacementTier tier) =>
        group == LimbGroup.Digits && tier == ReplacementTier.Bionic ? ReplacementTier.Prosthetic : tier;

    private static (string Single, string Multiple) ReplacementThoughts(LimbGroup group, ReplacementTier tier)
    {
        if (group == LimbGroup.Digits)
        {
            return tier == ReplacementTier.Archotech
                ? ("ColonistGotArchotechFingerToe", null)
                : ("ColonistGotProstheticFingerToe", "ColonistGotMultipleProstheticFingersToes");
        }

        string part = group == LimbGroup.Arms ? "Arm" : "Leg";
        return ($"ColonistGot{tier}{part}", $"ColonistGotBoth{tier}{part}s");
    }

    private static void MatchCount(MemoryThoughtHandler memories, string single, string multiple,
        int count, bool gain, bool applyIdeology)
    {
        var singleDef = DefDatabase<ThoughtDef>.GetNamedSilentFail(Prefix + single);
        if (singleDef == null)
            return;

        var multipleDef = multiple == null ? null : DefDatabase<ThoughtDef>.GetNamedSilentFail(Prefix + multiple);
        var target = count == 0 ? null : count > 1 && multipleDef != null ? multipleDef : singleDef;
        var existingSingle = memories.GetFirstMemoryOfDef(singleDef);
        var existingMultiple = multipleDef == null ? null : memories.GetFirstMemoryOfDef(multipleDef);

        if (existingSingle != null && (target == null || (target == multipleDef && (gain || existingMultiple != null))))
            memories.RemoveMemory(existingSingle);
        if (existingMultiple != null && target != multipleDef)
            memories.RemoveMemory(existingMultiple);

        if (target == null)
            return;

        if (gain)
        {
            Gain(memories, target, applyIdeology);
        }
        else if (target == singleDef && existingSingle == null && existingMultiple != null)
        {
            // Keep the original expiry clock when one of a pair is restored or removed.
            if (existingMultiple.age < singleDef.DurationTicks)
                Gain(memories, singleDef, applyIdeology, existingMultiple);
        }
    }

    internal static void GainRegrowth(MemoryThoughtHandler memories, LimbGroup group)
    {
        var suffix = group switch
        {
            LimbGroup.Digits => "FingerToe",
            LimbGroup.Arms => "Arm",
            _ => "Leg"
        };
        var def = DefDatabase<ThoughtDef>.GetNamedSilentFail(Prefix + "LimbGrewBack" + suffix);
        if (def != null && memories.pawn.story?.traits != null)
            memories.TryGainMemory(def);
    }

    private static void Gain(MemoryThoughtHandler memories, ThoughtDef def, bool applyIdeology,
        Thought_Memory previous = null)
    {
        if (memories.pawn.story?.traits == null)
            return;

        var thought = (Thought_Memory)ThoughtMaker.MakeThought(def);
        if (previous != null)
        {
            // A downgrade continues the existing memory without replaying its thought bubble.
            if (ThoughtUtility.CanGetThought(memories.pawn, def))
            {
                thought.pawn = memories.pawn;
                thought.age = previous.age;
                thought.moodPowerFactor = previous.moodPowerFactor;
                memories.Memories.Add(thought);
            }
        }
        else
        {
            ApplyModifiers(memories.pawn, thought, applyIdeology);
            memories.TryGainMemory(thought);
        }
    }

    private static void ApplyModifiers(Pawn pawn, Thought_Memory thought, bool applyIdeology)
    {
        if (applyIdeology && ModsConfig.IdeologyActive && pawn.Ideo?.PreceptsListForReading is { } precepts)
        {
            foreach (var precept in precepts)
            {
                if (precept.def.defName == "BodyMod_Approved")
                    thought.moodPowerFactor += 0.5f;
                else if (precept.def.defName == "BodyMod_Disapproved")
                    thought.moodPowerFactor -= 0.5f;
            }
        }

        var traits = pawn.story?.traits;
        if (traits == null)
            return;

        if (traits.HasTrait(DefDatabase<TraitDef>.GetNamedSilentFail("BodyPurist")))
            thought.moodPowerFactor -= 1f;
        else if (traits.HasTrait(DefDatabase<TraitDef>.GetNamedSilentFail("Transhumanist")))
            thought.moodPowerFactor += 0.5f;
    }
}
