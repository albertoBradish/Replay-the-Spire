using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace SpireReplay.Playback;

internal static class ReplayTrail
{
    // The game interpolates once per 48 canvas pixels. A teleport across more than
    // two 1920-wide canvases should start a new stroke, not draw through the gap.
    private const float MaxSegment = 4096;
    private const int MaxPoints = 256;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(NCardTrail), nameof(NCardTrail._Process)),
            prefix: new HarmonyMethod(typeof(ReplayTrail), nameof(BeforeProcess)));

    private static bool BeforeProcess(NCardTrail __instance, Node2D ____parent,
        List<float> ____pointAge, ref Vector2? ____lastPointPosition)
    {
        if (!ReplayPlayer.IsActive) return true;
        if (!GodotObject.IsInstanceValid(____parent)) return false;
        var position = ____parent.GlobalPosition;
        bool finite = position.IsFinite();
        int count = __instance.GetPointCount();
        if (!finite || count != ____pointAge.Count || count >= MaxPoints ||
            ____lastPointPosition is { } last && (!last.IsFinite() || last.DistanceSquaredTo(position) > MaxSegment * MaxSegment))
        {
            __instance.ClearPoints();
            ____pointAge.Clear();
            ____lastPointPosition = null;
        }
        return finite;
    }
}
