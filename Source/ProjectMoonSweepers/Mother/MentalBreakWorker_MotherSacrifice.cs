using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// N'autorise la crise de sacrifice que pour un Sweeper, quand au moins
    /// une Mother de la colonie est affamée, et seulement s'il existe une
    /// Mother atteignable depuis la position actuelle du pawn.
    ///
    /// NOTE : le namespace exact de MentalBreakWorker n'a pas pu être
    /// confirmé par décompilation (seuls les XML de Defs étaient
    /// disponibles). Verse.AI est la meilleure supposition informée, car
    /// c'est là que vit MentalBreaker, la classe qui appelle
    /// Worker.BreakCanOccur(pawn). Si le build échoue encore sur cette
    /// ligne, il suffit de me donner le using/namespace réel de
    /// MentalBreakWorker pour corriger en un coup.
    /// </summary>
    public class MentalBreakWorker_MotherSacrifice : MentalBreakWorker
    {
        public override bool BreakCanOccur(Pawn pawn)
        {
            if (!base.BreakCanOccur(pawn)) return false;
            if (!SweeperUtils.IsSweeper(pawn)) return false;

            GameComponent_MotherNetwork net = GameComponent_MotherNetwork.Instance;
            if (net == null || !net.AnyMotherStarving) return false;

            return MotherSacrificeUtils.FindReachableMotherCore(pawn) != null;
        }
    }
}
