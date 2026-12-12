#nullable disable
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace SpireAdvisor.Game;

/// <summary>
/// Multiplayer "busy" checks. The game's action queues and executor are shared by every player, so the solo checks would
/// treat a teammate's work (claiming their gold, picking their card) as this client's screen being busy, and auto-play
/// would wait on the reward screen with the advice already shown. Solo, or anything unknown: the solo answer unchanged.
/// </summary>
public static class MpBusy
{
    private static long _lastQuietLog;
    private static long _lastPendLog;

    /// <summary>Scanner.Quiet in multiplayer: actions that belong to teammates do not make this client's screen busy.</summary>
    public static bool QuietOr(bool quiet, RunManager rm)
    {
        RunState run = rm?.DebugOnlyGetState();
        if (quiet || run == null || !Seats.IsMultiplayer(run))
        {
            return quiet;
        }
        Player me = Seats.LocalPlayer(run);
        if (me == null)
        {
            return quiet;
        }
        try
        {
            HashSet<ulong> mates = new HashSet<ulong>();
            IReadOnlyList<Player> ps = run.Players;
            for (int i = 0; i < ps.Count; i++)
            {
                if (ps[i] != null && !ReferenceEquals(ps[i], me))
                {
                    mates.Add(ps[i].NetId);
                }
            }
            if (mates.Count == 0)
            {
                return false;
            }
            List<object> mateActions = new List<object>();
            System.Collections.IEnumerable queues = Get(Get(rm, "ActionQueueSet"), "_actionQueues") as System.Collections.IEnumerable;
            if (queues == null)
            {
                return false;
            }
            foreach (object q in queues)
            {
                if (q == null)
                {
                    continue;
                }
                ulong owner = Convert.ToUInt64(Get(q, "ownerId"));
                System.Collections.IEnumerable acts = Get(q, "actions") as System.Collections.IEnumerable;
                if (acts == null)
                {
                    return false;
                }
                bool mine = !mates.Contains(owner);
                foreach (object a in acts)
                {
                    if (mine)
                    {
                        QuietLog("busy: own queue has " + a.GetType().Name);
                        return false;
                    }
                    mateActions.Add(a);
                }
            }
            object ex = Get(rm, "ActionExecutor");
            object cur = Get(ex, "CurrentlyRunningAction");
            if (cur == null)
            {
                if ((bool)Get(ex, "IsRunning"))
                {
                    QuietLog("busy: executor running");
                    return false;
                }
                if (mateActions.Count > 0)
                {
                    QuietLog("ignoring " + mateActions.Count + " queued teammate action(s)");
                }
                return true;
            }
            bool mateRunning = false;
            for (int i = 0; i < mateActions.Count; i++)
            {
                if (ReferenceEquals(mateActions[i], cur))
                {
                    mateRunning = true;
                    break;
                }
            }
            if (!mateRunning)
            {
                System.Reflection.PropertyInfo op = cur.GetType().GetProperty("OwnerId");
                object ov = op != null && op.GetIndexParameters().Length == 0 ? op.GetValue(cur) : null;
                if (ov != null && mates.Contains(Convert.ToUInt64(ov)))
                {
                    mateRunning = true;
                }
            }
            if (mateRunning)
            {
                QuietLog("ignoring teammate action " + cur.GetType().Name);
                return true;
            }
            QuietLog("busy: running " + cur.GetType().Name);
            return false;
        }
        catch (Exception e)
        {
            QuietLog("check failed, keeping the game's answer: " + e.GetType().Name + " " + e.Message);
            return false;
        }
    }

    /// <summary>
    /// Reward screen in multiplayer: a gold reward this client already claimed, whose claim is still finishing
    /// (gold animation / sync with teammates), does not keep the rest of the screen busy.
    /// </summary>
    public static bool PendingOr(bool pending, RewardsSet set)
    {
        RunState run = RunManager.Instance?.DebugOnlyGetState();
        if (!pending || set == null || run == null || !Seats.IsMultiplayer(run))
        {
            return pending;
        }
        int ignored = 0;
        foreach ((Reward reward, System.Threading.Tasks.Task task) in AsyncActivityTracker.PendingRewardSelects)
        {
            if (task.IsCompleted || !set.Rewards.Contains(reward))
            {
                continue;
            }
            if (reward is GoldReward && reward.SuccessfullySelected)
            {
                ignored++;
                continue;
            }
            PendLog("busy: pending " + reward.GetType().Name);
            return true;
        }
        PendLog("ignoring " + ignored + " claimed gold reward(s) still finishing");
        return false;
    }

    private static object Get(object o, string name)
    {
        if (o == null)
        {
            return null;
        }
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        for (Type t = o.GetType(); t != null; t = t.BaseType)
        {
            System.Reflection.PropertyInfo p = t.GetProperty(name, F);
            if (p != null && p.GetIndexParameters().Length == 0)
            {
                return p.GetValue(o);
            }
            System.Reflection.FieldInfo f = t.GetField(name, F);
            if (f != null)
            {
                return f.GetValue(o);
            }
        }
        throw new MissingMemberException(o.GetType().Name, name);
    }

    private static void QuietLog(string s)
    {
        long now = Environment.TickCount64;
        if (now - _lastQuietLog >= 10000 || _lastQuietLog == 0)
        {
            _lastQuietLog = now;
            Log.Info("mp quiet: " + s);
        }
    }

    private static void PendLog(string s)
    {
        long now = Environment.TickCount64;
        if (now - _lastPendLog >= 10000 || _lastPendLog == 0)
        {
            _lastPendLog = now;
            Log.Info("mp reward: " + s);
        }
    }
}
