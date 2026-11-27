using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

[HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.RestorePart))]
internal static class Patch_RestorePart
{
    [HarmonyPrefix]
    private static void Prefix(Pawn ___pawn, BodyPartRecord part, Hediff diffException,
        out List<BodyPartRecord> __state)
    {
        __state = null;
        if (part == null || diffException is Hediff_MissingPart or Hediff_AddedPart ||
            Patch_InstallArtificialBodyPart.IsInstallingOn(___pawn) ||
            ThoughtUtils.GetMemories(___pawn) == null)
            return;

        var hediffSet = ___pawn.health.hediffSet;
        foreach (var missing in hediffSet.GetMissingPartsCommonAncestors())
        {
            if (CommonUtils.GetGroup(missing.Part) != null && CommonUtils.IsWithin(missing.Part, part))
                (__state ??= new List<BodyPartRecord>()).Add(missing.Part);
        }

        foreach (var hediff in hediffSet.hediffs)
        {
            if (hediff is Hediff_AddedPart && CommonUtils.GetGroup(hediff.Part) != null &&
                CommonUtils.IsWithin(hediff.Part, part))
                (__state ??= new List<BodyPartRecord>()).Add(hediff.Part);
        }
    }

    [HarmonyPostfix]
    private static void Postfix(Pawn ___pawn, BodyPartRecord part, Hediff diffException,
        List<BodyPartRecord> __state)
    {
        // The game also calls RestorePart while adding a missing part or an implant.
        // AddDirect handles those mutations once the final hediffs are in place.
        if (part == null || diffException is Hediff_MissingPart or Hediff_AddedPart ||
            ThoughtUtils.GetMemories(___pawn) is not { } memories)
            return;

        // RestorePart removes hediffs directly and never calls RemoveHediff.
        ThoughtUtils.Reconcile(memories);
        if (__state == null)
            return;

        var hediffSet = ___pawn.health.hediffSet;
        foreach (var restored in __state)
        {
            if (!hediffSet.PartIsMissing(restored) &&
                !hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(restored))
                ThoughtUtils.GainRegrowth(memories, CommonUtils.GetGroup(restored).Value);
        }
    }
}

[HarmonyPatch(typeof(Recipe_InstallArtificialBodyPart), nameof(Recipe_InstallArtificialBodyPart.ApplyOnPawn))]
internal static class Patch_InstallArtificialBodyPart
{
    [ThreadStatic]
    private static Pawn patient;

    internal static bool IsInstallingOn(Pawn pawn) => patient == pawn;

    [HarmonyPrefix]
    private static void Prefix(Pawn pawn, out Pawn __state)
    {
        // Surgery restores the site before installing the new part. Suppress the
        // natural-regrowth reward during that intermediate operation.
        __state = patient;
        patient = pawn;
    }

    [HarmonyFinalizer]
    private static void Finalizer(Pawn __state)
    {
        patient = __state;
    }
}
