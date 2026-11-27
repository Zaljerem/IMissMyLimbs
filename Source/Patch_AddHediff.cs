using HarmonyLib;
using Verse;

// AddDirect covers the tracker, mods using the hediff set, and recursive game additions.
[HarmonyPatch(typeof(HediffSet), nameof(HediffSet.AddDirect))]
internal static class Patch_AddHediff
{
    [HarmonyPostfix]
    private static void Postfix(HediffSet __instance, Hediff hediff)
    {
        if (hediff is not (Hediff_MissingPart or Hediff_AddedPart) ||
            ThoughtUtils.GetMemories(hediff.pawn) is not { } memories ||
            !__instance.hediffs.Contains(hediff))
            return;

        var group = CommonUtils.GetGroup(hediff.Part);
        if (hediff is Hediff_MissingPart missing)
        {
            // RimWorld also creates missing-part entries for descendants of severed or
            // replaced parts. Award a loss memory only at the root of a missing subtree.
            if (!__instance.GetMissingPartsCommonAncestors().Contains(missing))
                return;

            ThoughtUtils.Reconcile(memories, newLoss: group);
        }
        else
        {
            var replacement = (Hediff_AddedPart)hediff;
            if (__instance.PartIsMissing(replacement.Part))
                return;

            ThoughtUtils.Reconcile(memories, newReplacement: replacement);
        }
    }
}
