using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using SpireHost.Driver;

namespace SpireAdvisor.Game;

/// <summary>
/// "Follow teammates" (multiplayer, off by default, toggled in the settings panel): on the map, wait until every
/// teammate has voted for the next point, then only offer the point(s) with the most teammate votes. One winner is
/// taken as an auto step; a tie is left to the advisor among the tied points. Solo runs are never affected.
/// </summary>
public static class TeamFollow
{
    public const string WaitingNote = "following teammates: waiting for map votes";

    /// <summary>The advisor's config (set at startup); the toggle is its <see cref="Config.FollowTeamMap"/>.</summary>
    public static Config? Cfg;

    public static bool Enabled => Cfg?.FollowTeamMap == true;

    private static bool _warned;

    /// <summary>
    /// Narrows a built MAP decision to the teammates' most-voted point(s). False (with <paramref name="note"/>) while a
    /// teammate has not voted yet: the screen is then treated as busy and nothing is clicked.
    /// </summary>
    public static bool FilterMap(RunState run, Player me, Decision d, out string note)
    {
        note = "";
        if (!Enabled || run.Players.Count < 2 || d.Kind != DecisionKind.Map)
        {
            return true;
        }
        MapSelectionSynchronizer sync = RunManager.Instance.MapSelectionSynchronizer;
        List<MapCoord> coords = new List<MapCoord>(4);
        List<int> counts = new List<int>(4);
        int best = 0;
        foreach (Player p in run.Players)
        {
            if (p == null || ReferenceEquals(p, me))
            {
                continue;
            }
            MapVote? vote = sync.GetVote(p);
            if (!vote.HasValue)
            {
                note = WaitingNote;
                return false;
            }
            int k = IndexOf(coords, vote.Value.coord);
            if (k < 0)
            {
                coords.Add(vote.Value.coord);
                counts.Add(0);
                k = coords.Count - 1;
            }
            counts[k]++;
            best = Math.Max(best, counts[k]);
        }
        if (best == 0)
        {
            return true;
        }
        List<LegalAction> keep = new List<LegalAction>(d.Actions.Count);
        foreach (LegalAction a in d.Actions)
        {
            int k = a.Verb == Verb.Travel ? IndexOf(coords, a.Source.MapPoint.coord) : -1;
            if (k >= 0 && counts[k] == best)
            {
                keep.Add(a);
            }
        }
        if (keep.Count == 0)
        {
            if (!_warned)
            {
                _warned = true;
                Log.Warn("follow teammates: their most-voted point is not travelable from here; deciding normally");
            }
            return true;
        }
        _warned = false;
        if (keep.Count < d.Actions.Count)
        {
            d.Actions.Clear();
            d.Actions.AddRange(keep);
        }
        return true;
    }

    private static int IndexOf(List<MapCoord> coords, MapCoord c)
    {
        for (int i = 0; i < coords.Count; i++)
        {
            if (coords[i] == c)
            {
                return i;
            }
        }
        return -1;
    }
}
