using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace SpireHost.Driver;

// The members of the host's RunContext / EpisodeCounters that the encoder (HostSrc, unmodified) reads, implemented for
// the real client. Solo runs have one seat; in a multiplayer run the advisor encodes the local player's seat (SEAT view)
// and the per-seat members below report what this client can see of its teammates.

/// <summary>Public win history (obs O3, GLOBAL 44-48): the host counts CombatManager.CombatWon; see SpireAdvisor.Game.WinHistory.</summary>
public sealed class EpisodeCounters
{
    public long CombatsWon;
    public int ElitesWon;
    public int BossesWon;
    public int LastWonRoomType = -1;
    public int LastWonTotalFloor = -1;
}

public sealed class RunContext
{
    public RunContext(RunState run, EpisodeCounters counters)
    {
        Run = run;
        Counters = counters;
    }

    public RunState Run { get; }

    public RunManager RunManager => RunManager.Instance;

    public EpisodeCounters Counters { get; }

    /// <summary>Public draw-pile position knowledge maintained by read-only Harmony hooks (DrawKnowledgeTracker).</summary>
    public DrawPileKnowledge DrawKnowledge { get; } = new DrawPileKnowledge();

    public bool IntentPerformed(Creature enemy) => SpireAdvisor.Game.IntentTracker.IntentPerformed(enemy);

    /// <summary>Single seat: the local potion popup's view (RunContext.IsPotionQueued without a multi-seat run).</summary>
    public bool IsPotionQueued(PotionModel potion) => potion.IsQueued;

    /// <summary>
    /// Multi-seat runs (obs erratum H5, GLOBAL 52-55): the screen a teammate has open, as far as this client can tell
    /// from public state. The acting (local) seat's own screen is the frame's kind and is not asked here. During a combat
    /// every living teammate is in it; outside combat the teammate's screen is not known here (0 = none / waiting).
    /// </summary>
    public DecisionKind SeatScreen(int seat)
    {
        if (seat < 0 || seat >= Run.Players.Count)
        {
            return DecisionKind.None;
        }
        if (CombatManager.Instance?.IsInProgress == true && Run.Players[seat].Creature.IsAlive)
        {
            return DecisionKind.Combat;
        }
        return DecisionKind.None;
    }

    /// <summary>
    /// Multi-seat runs (obs erratum H5, GLOBAL 56-59): the public status bits of a seat that this client can read from
    /// the run itself. RestDone comes from the run history of the current rest site; the vote bits (map, shared event,
    /// treasure, act change) are left at 0 because the client keeps them inside its network synchronizers.
    /// </summary>
    public int SeatStatusBits(int seat)
    {
        if (seat < 0 || seat >= Run.Players.Count)
        {
            return 0;
        }
        int bits = 0;
        try
        {
            if (Run.CurrentRoom is RestSiteRoom
                && (Run.CurrentMapPointHistoryEntry?.GetEntry(Run.Players[seat].NetId).RestSiteChoices.Count ?? 0) > 0)
            {
                bits |= (int)SeatStatus.RestDone;
            }
        }
        catch (Exception)
        {
            // A history entry that is not there yet for a joining player: no bit.
        }
        return bits;
    }
}
