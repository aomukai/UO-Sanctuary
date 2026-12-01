// SPDX-License-Identifier: GPL-3.0-or-later
using System;

namespace Sanctuary;

internal struct CompanionBarks
{
    internal const long RoutineCooldownMs = 60 * 60 * 1000;
    internal long NextRoutine { get; private set; }
    internal string LastLine { get; private set; }

    internal bool RoutineReady(long now) => now >= NextRoutine;

    internal string Take(string[] lines, long now, bool immediate = false)
    {
        if (!immediate && !RoutineReady(now))
            return null;

        int choices = 0;
        foreach (string line in lines)
            if (line != LastLine)
                choices++;
        if (choices == 0)
            return null;

        int pick = Random.Shared.Next(choices);
        foreach (string line in lines)
        {
            if (line == LastLine || pick-- != 0)
                continue;

            LastLine = line;
            if (!immediate)
                NextRoutine = now + RoutineCooldownMs;
            return line;
        }

        return null;
    }
}
