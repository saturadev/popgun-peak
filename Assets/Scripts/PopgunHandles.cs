#if UNITY_EDITOR && SATURA_SPACE
using System.Collections;
using SaturaSpace;
using UnityEngine;

namespace Popgun
{
    public static class PopgunHandles
    {
        static Game G => Game.I;

        [SaturaHandle("Starts the round from the title screen")]
        public static string StartRound() { G.StartRound(); return State(); }

        [SaturaHandle("Turns the autopilot bot on or off")]
        public static string Bot(bool on) { G.bot = on; return State(); }

        [SaturaHandle("Fires the popgun toward a world point offset from the player (dx, dy)")]
        public static string FireAt(float dx, float dy) { G.Fire(G.pos + new Vector3(dx, dy, 0)); return State(); }

        [SaturaHandle("Waits game seconds or until the run ends, yields the state")]
        public static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && G.state != GameState.Over) yield return null;
            yield return State();
        }

        [SaturaHandle("Removes every spike (for long bot runs)")]
        public static string NoSpikes() { foreach (var s in G.spikes) s.t.gameObject.SetActive(false); G.spikes.Clear(); return State(); }

        [SaturaHandle("Game state summary")]
        public static string State()
        {
            var g = G;
            return $"state={g.state} h={g.Height:0.0} score={g.Score} ammo={g.ammo} shots={g.shots} pops={g.pops} combo={g.combo} bestCombo={g.bestCombo} landings={g.landings} dries={g.dries} grounded={(g.ground != null)} pos={g.pos} vel={g.vel} camY={g.camY:0.0} bottom={(g.camY - g.viewHalfH):0.0} ledges={g.ledges.Count} goons={g.goons.Count} spikes={g.spikes.Count} cause={g.deathCause} t={g.aliveTime:0.0} fps={1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0}";
        }
    }
}
#endif
