using Verse;

namespace PhantomLimbsPhantoms
{
    public class StaticStateReset : GameComponent
    {
        public StaticStateReset(Game game)
        {
            AnimalBody.ClearState();
            FloatingThrone.ClearState();
            PopBodyFlyer.ClearState();
            PedestalRest.ClearState();
            OverclockCorpse.ClearState();
            PhantomBody.Pending.Clear();
        }
    }
}
