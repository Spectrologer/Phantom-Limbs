using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public static class InhabitAnimation
    {
        private const string Path = "Things/PLPH/Inhabit/";
        private const int Shapes = 3;
        private const int Frames = 6;
        private const int Tendrils = 6;

        private const int OutTicks = 90;
        private const int BackTicks = 90;
        private static readonly IntRange PauseTicks = new IntRange(20, 110);

        private const int FirstRetract = 300;
        private const int RetractInterval = 52;
        private const int RetractJitter = 8;
        private static readonly int[] RetractOrder = { 0, 5, 2, 4, 1, 3 };

        private const int SettleTicks = 1250;

        private static readonly Vector3 Raise = new Vector3(0f, 0f, 5f / (256f / 1.5f));

        private static readonly Vector2 TendrilSize = new Vector2(128f / 236f, 320f / 236f);
        private const float RootFromTop = 10f / 236f;

        private const float TendrilLayer = 46f;

        private static readonly Vector3[] Roots =
        {
            new Vector3(-0.146f, 0f, 0.12f),
            new Vector3(-0.003f, 0f, 0.12f),
            new Vector3(0.141f, 0f, 0.12f),
        };

        private static readonly int[] StubOf = { 0, 0, 1, 1, 2, 2 };
        private static readonly float[] Fan = { 40f, 30f, 10f, -10f, -30f, -40f };
        private const float AngleJitter = 10f;
        private static readonly FloatRange LengthRange = new FloatRange(0.8f, 1.1f);

        private static readonly Material[,] TendrilMats = new Material[Shapes, Frames];

        static InhabitAnimation()
        {
            string[] names = { "A", "B", "C" };
            for (int s = 0; s < Shapes; s++)
            {
                for (int f = 0; f < Frames; f++)
                {
                    TendrilMats[s, f] = MaterialPool.MatFrom(Path + "Tendril_" + names[s] + (f + 1), ShaderDatabase.Transparent);
                }
            }
        }

        public static void Draw(Pawn pawn, Vector3 drawLoc)
        {
            if (!(pawn.jobs?.curDriver is JobDriver_InhabitCorpse driver) || !driver.Probing)
            {
                return;
            }
            Corpse corpse = driver.Corpse;
            if (corpse == null || !corpse.Spawned)
            {
                return;
            }
            Vector3 centre = drawLoc + Raise;
            int elapsed = Find.TickManager.TicksGame - driver.ProbeStart;
            float y = drawLoc.y + PawnRenderUtility.AltitudeForLayer(TendrilLayer);
            Vector3 target = corpse.DrawPos;
            float pull = driver.PullProgress;
            for (int i = 0; i < Tendrils; i++)
            {
                DrawTendril(pawn, i, elapsed, centre + Roots[StubOf[i]], target, y, pull);
            }
        }

        public static Vector3 PullOffset(Pawn pawn, Vector3 drawPos)
        {
            if (!(pawn.jobs?.curDriver is JobDriver_InhabitCorpse driver) || !driver.Pulling)
            {
                return Vector3.zero;
            }
            Corpse corpse = driver.Corpse;
            if (corpse == null || !corpse.Spawned)
            {
                return Vector3.zero;
            }
            Vector3 to = corpse.DrawPos - pawn.Drawer.renderer.BaseHeadOffsetAt(Rot4.South) - drawPos;
            to.y = 0f;
            float p = driver.PullProgress;
            return to * (p * p * (3f - 2f * p));
        }

        private static readonly float[] FrameLength = { 0.40f, 0.39f, 0.51f, 0.68f, 0.84f, 1f };

        private static void DrawTendril(Pawn pawn, int index, int elapsed, Vector3 root, Vector3 target, float y, float pull)
        {
            int seed = Gen.HashCombineInt(pawn.thingIDNumber, index * 7919);
            int t = elapsed - index * 25 - Range(seed, 0, 30);
            if (t < 0)
            {
                return;
            }
            int frame;
            int cycle = 0;
            if (t < OutTicks)
            {
                frame = t * Frames / OutTicks;
            }
            else
            {
                frame = Frames - 1;
                int turn = System.Array.IndexOf(RetractOrder, index);
                int settle = (Hediff_AnimalBody.Settings?.attachTicks ?? 5000) - SettleTicks + turn * SettleTicks / Tendrils;
                int m = (elapsed - FirstRetract - turn * RetractInterval) / (Tendrils * RetractInterval) + 1;
                while (m >= 0 && (RetractStart(pawn, m * Tendrils + turn) > elapsed
                    || RetractStart(pawn, m * Tendrils + turn) + BackTicks + PauseTicks.max + OutTicks > settle))
                {
                    m--;
                }
                if (m >= 0)
                {
                    int k = m * Tendrils + turn;
                    int pause = Range(Gen.HashCombineInt(pawn.thingIDNumber, k * 15485863), PauseTicks.min, PauseTicks.max);
                    cycle = m + 1;
                    int at = elapsed - RetractStart(pawn, k);
                    if (at < BackTicks)
                    {
                        frame = Frames - 1 - at * Frames / BackTicks;
                        cycle = m;
                    }
                    else if (at < BackTicks + pause)
                    {
                        return;
                    }
                    else if (at < BackTicks + pause + OutTicks)
                    {
                        frame = (at - BackTicks - pause) * Frames / OutTicks;
                    }
                }
            }

            int loop = Gen.HashCombineInt(seed, cycle);
            int shape = Range(loop, 0, Shapes - 1);
            bool mirror = Range(loop ^ 0x2c1b, 0, 1) == 1;
            float length = Mathf.Lerp(LengthRange.min, LengthRange.max, Range(loop ^ 0x7f4a, 0, 1000) / 1000f);
            float angle = Angle(root, target) + Fan[index] + (Range(loop ^ 0x1d3f, 0, 1000) / 1000f * 2f - 1f) * AngleJitter;
            if (pull > 0f)
            {
                float left = 1f - pull * pull * (3f - 2f * pull);
                if (left < 0.06f)
                {
                    return;
                }
                frame = Mathf.Clamp(Mathf.CeilToInt(left * Frames) - 1, 0, Frames - 1);
                length *= left / FrameLength[frame];
            }
            else if (frame == Frames - 1)
            {
                angle += Mathf.Sin((Find.TickManager.TicksGame + index * 40) * 0.08f) * 4f;
            }

            root.y = y;
            Vector3 size = new Vector3(TendrilSize.x * length, 1f, TendrilSize.y * length);
            Vector3 hang = new Vector3(0f, 0f, -(size.z / 2f - RootFromTop * length));
            Matrix4x4 matrix = Matrix4x4.TRS(root, Quaternion.AngleAxis(angle, Vector3.up), Vector3.one)
                * Matrix4x4.TRS(hang, Quaternion.identity, size);
            GenDraw.DrawMeshNowOrLater(mirror ? MeshPool.plane10Flip : MeshPool.plane10, matrix, TendrilMats[shape, frame], false);
        }

        private static int RetractStart(Pawn pawn, int k)
        {
            int jitter = Range(Gen.HashCombineInt(pawn.thingIDNumber, k * 104729), -RetractJitter, RetractJitter);
            return FirstRetract + k * RetractInterval + jitter;
        }

        private static float Angle(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            if (d.x * d.x + d.z * d.z < 0.0001f)
            {
                return 0f;
            }
            return Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
        }

        private static int Range(int hash, int min, int max)
        {
            uint h = (uint)hash;
            h ^= h >> 16;
            h *= 0x7feb352d;
            h ^= h >> 15;
            h *= 0x846ca68b;
            h ^= h >> 16;
            return min + (int)(h % (uint)(max - min + 1));
        }
    }

    [HarmonyPatch(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.DrawPos), MethodType.Getter)]
    public static class Patch_DrawPos_InhabitPull
    {
        public static void Postfix(Pawn ___pawn, ref Vector3 __result)
        {
            if (___pawn?.jobs?.curDriver is JobDriver_InhabitCorpse)
            {
                __result += InhabitAnimation.PullOffset(___pawn, __result);
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_DrawAt_InhabitAnimation
    {
        private static System.Reflection.MethodBase Target => AccessTools.Method(typeof(Pawn), "DrawAt");

        public static bool Prepare() => Target != null;

        public static System.Reflection.MethodBase TargetMethod() => Target;

        public static void Postfix(Pawn __instance, Vector3 drawLoc)
        {
            InhabitAnimation.Draw(__instance, drawLoc);
        }
    }
}
