using System;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using SpireAdvisor.Decisions;

namespace SpireAdvisor.Game;

/// <summary>
/// Multiplayer seat (position) recognition. A seat is the index of a player in <see cref="RunState.Players"/>; the
/// local seat is the one whose <see cref="Player.NetId"/> equals <see cref="LocalContext.NetId"/> (the id of this
/// client's player). In a solo run there is a single seat 0. The advisor builds every decision for the local seat,
/// so the HUD, the highlights and the single-step / auto-play clicks always act for the player on this machine.
/// Main thread only (the encoder sets <see cref="LocalContext.NetId"/> per seat while it encodes and restores it).
/// </summary>
public static class Seats
{
    public const int MaxSeats = 4;

    public static bool IsMultiplayer(RunState? run) => run != null && run.Players.Count > 1;

    /// <summary>The local player's seat, 0 in a solo run, or -1 while it cannot be resolved (e.g. still joining).</summary>
    public static int Local(RunState? run)
    {
        if (run == null || run.Players.Count == 0)
        {
            return -1;
        }
        if (run.Players.Count == 1)
        {
            return 0;
        }
        ulong? me = LocalContext.NetId;
        if (!me.HasValue)
        {
            return -1;
        }
        for (int i = 0; i < run.Players.Count && i < MaxSeats; i++)
        {
            Player? p = run.Players[i];
            if (p != null && p.NetId == me.Value)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The local player, or null while the local seat cannot be resolved.</summary>
    public static Player? LocalPlayer(RunState? run)
    {
        int s = Local(run);
        return s >= 0 ? run!.Players[s] : null;
    }

    /// <summary>The seat of <paramref name="player"/> in <paramref name="run"/>, or -1.</summary>
    public static int Of(RunState? run, Player? player)
    {
        if (run == null || player == null)
        {
            return -1;
        }
        for (int i = 0; i < run.Players.Count; i++)
        {
            if (ReferenceEquals(run.Players[i], player))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The seat of the player who owns <paramref name="c"/> (the player's own creature or a pet), or -1.</summary>
    public static int OfCreature(RunState? run, Creature? c)
    {
        if (run == null || c == null)
        {
            return -1;
        }
        if (c.IsPlayer)
        {
            return Of(run, c.Player);
        }
        return c.PetOwner != null ? Of(run, c.PetOwner) : -1;
    }

    /// <summary>"2号位" / "P2" (seats are shown 1-based, in the order of the run's player list).</summary>
    public static string Label(int seat)
    {
        if (seat < 0)
        {
            return "?";
        }
        return Labels.Chinese ? $"{seat + 1}号位" : $"P{seat + 1}";
    }

    /// <summary>"2号位 储君" / "P2 Regent".</summary>
    public static string Describe(RunState? run, int seat)
    {
        string label = Label(seat);
        if (run == null || seat < 0 || seat >= run.Players.Count)
        {
            return label;
        }
        string? entry = null;
        try
        {
            entry = run.Players[seat]?.Character?.Id.Entry;
        }
        catch (Exception)
        {
        }
        return string.IsNullOrEmpty(entry) ? label : label + " " + Labels.CharacterName(entry);
    }

    /// <summary>
    /// The HUD line for a multiplayer run: "多人 · 你在 2号位 储君（共 3 人）"; empty in a solo run.
    /// </summary>
    public static string HudLine(RunState? run, int seat)
    {
        if (!IsMultiplayer(run))
        {
            return "";
        }
        int n = run!.Players.Count;
        return Labels.Chinese
            ? $" · 多人 · 你在 {Describe(run, seat)}（共 {n} 人）"
            : $" · co-op · you are {Describe(run, seat)} ({n} players)";
    }
}
