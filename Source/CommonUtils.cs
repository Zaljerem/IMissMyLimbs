using RimWorld;
using Verse;

internal enum LimbGroup
{
    Digits,
    Arms,
    Legs
}

internal enum ReplacementTier
{
    Prosthetic,
    Bionic,
    Archotech
}

internal static class CommonUtils
{
    internal static LimbGroup? GetGroup(BodyPartRecord part)
    {
        var def = part?.def;
        if (def == BodyPartDefOf.Arm && def != null)
            return LimbGroup.Arms;
        if (def == BodyPartDefOf.Leg && def != null)
            return LimbGroup.Legs;
        if (def?.defName is string name && (name.Contains("Finger") || name.Contains("Toe")))
            return LimbGroup.Digits;

        return null;
    }

    internal static ReplacementTier GetTier(Hediff_AddedPart replacement)
    {
        // The hediff type identifies replacements. Names only distinguish their mood tiers.
        var name = replacement.def.defName;
        if (name.Contains("Archotech", System.StringComparison.OrdinalIgnoreCase))
            return ReplacementTier.Archotech;
        if (name.Contains("Bionic", System.StringComparison.OrdinalIgnoreCase))
            return ReplacementTier.Bionic;

        return ReplacementTier.Prosthetic;
    }

    internal static bool IsWithin(BodyPartRecord part, BodyPartRecord root)
    {
        for (; part != null; part = part.parent)
        {
            if (part == root)
                return true;
        }

        return false;
    }
}
