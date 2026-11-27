using HarmonyLib;
using RimWorld;
using Verse;

[HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.RemoveHediff))]
internal static class Patch_RemoveHediff
{
    [HarmonyPostfix]
    private static void Postfix(Hediff hediff, Pawn ___pawn)
    {
        if (hediff is Hediff_MissingPart or Hediff_AddedPart &&
            ThoughtUtils.GetMemories(___pawn) is { } memories)
            ThoughtUtils.Reconcile(memories);
    }
}

[HarmonyPatch(typeof(HediffSet), nameof(HediffSet.Clear))]
internal static class Patch_ClearHediffs
{
    [HarmonyPostfix]
    private static void Postfix(Pawn ___pawn)
    {
        // A bulk health reset clears the list without individual removal callbacks.
        if (ThoughtUtils.GetMemories(___pawn) is { } memories)
            ThoughtUtils.Reconcile(memories);
    }
}

[HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.ExposeData))]
internal static class Patch_LoadMemories
{
    [HarmonyPostfix]
    private static void Postfix(MemoryThoughtHandler __instance)
    {
        // The game has restored the pawn reference and hediff records by this point.
        // Repair stale saved memories without awarding fresh thoughts for old injuries.
        if (Scribe.mode == LoadSaveMode.PostLoadInit && __instance.pawn?.health?.hediffSet != null)
            ThoughtUtils.Reconcile(__instance);
    }
}
