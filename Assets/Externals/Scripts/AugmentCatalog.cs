using UnityEngine;

namespace FourCore
{
    public static class AugmentCatalog
    {
        public static bool IsPlaystyle(AugmentType type) => type == AugmentType.ChainBarrier || type == AugmentType.TimedBarrier;
        public static AugmentType[] Offer(bool hasPrimary)
        {
            AugmentType[] pool = hasPrimary
                ? new[] { AugmentType.ShieldEnergy, AugmentType.CoreRecovery, AugmentType.LongerFreeze, AugmentType.PortalKit }
                : new[] { AugmentType.ChainBarrier, AugmentType.TimedBarrier, AugmentType.ShieldEnergy,
                    AugmentType.CoreRecovery, AugmentType.LongerFreeze, AugmentType.PortalKit };
            for (int i = 0; i < 3; i++)
            {
                int pick = Random.Range(i, pool.Length);
                (pool[i], pool[pick]) = (pool[pick], pool[i]);
            }
            return new[] { pool[0], pool[1], pool[2] };
        }
        public static string Name(AugmentType type) => type switch
        {
            AugmentType.PortalKit => "PORTAL KIT", AugmentType.ChainBarrier => "CHAIN BARRIER", AugmentType.TimedBarrier => "TIMED BARRIER",
            AugmentType.ShieldEnergy => "SHIELD ENERGY +1", AugmentType.CoreRecovery => "CORE REPAIR +1", _ => $"TIME STOP +{GameBalance.Int("freeze_reward_bonus")}"
        };
        public static string Description(AugmentType type, RunState run) => type switch
        {
            AugmentType.PortalKit => "Get a portal pair.\nE places each end.\nTravel both ways,\n2 trips per pair.",
            AugmentType.ChainBarrier => "If a linked shield\nblocks, all linked\nshields explode and\nhit nearby cells.",
            AugmentType.TimedBarrier => "Shields explode 3\nturns after placing,\nhitting nearby foes.\nTimer shows on it.",
            AugmentType.ShieldEnergy => $"Energy and shield\ncap +1.\nBonus +{run.BonusShieldEnergy} -> +{run.BonusShieldEnergy + 1}",
            AugmentType.CoreRecovery => $"Cores repair faster\nevery move.\nRepair {1 + run.BonusCoreRecovery} -> {2 + run.BonusCoreRecovery}",
            _ => $"Time stop lasts\nlonger.\n{GameBalance.Int("freeze_moves") + run.BonusFreezeMoves} -> {GameBalance.Int("freeze_moves") + run.BonusFreezeMoves + GameBalance.Int("freeze_reward_bonus")} turns"
        };
        public static Color Color(AugmentType type) => type switch
        {
            AugmentType.ShieldEnergy => new Color(1f,.77f,.35f),
            AugmentType.ChainBarrier or AugmentType.TimedBarrier => new Color(1f,.43f,.36f),
            AugmentType.PortalKit => new Color(.4f,.78f,1f),
            AugmentType.CoreRecovery => new Color(.77f,.57f,1f),
            _ => new Color(.39f,.84f,1f)
        };
        public static string Category(AugmentType type) => type == AugmentType.PortalKit ? "ITEM" : IsPlaystyle(type) ? "PLAYSTYLE" : "UPGRADE";
    }
}
