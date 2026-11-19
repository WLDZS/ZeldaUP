using System;
using System.Collections;
using System.Globalization;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Math;

namespace Zelda.HotUpdate
{
    public static class BattleHudText
    {
        private sealed class RankingComparer : IComparer
        {
            internal static readonly RankingComparer Instance = new RankingComparer();

            public int Compare(object x, object y)
            {
                var first = (BattleParticipant)x;
                var second = (BattleParticipant)y;
                int rank = first.Rank.CompareTo(second.Rank);
                return rank != 0 ? rank : first.PlayerId.CompareTo(second.PlayerId);
            }
        }

        public static void FormatResult(BattleMatchSnapshot match, BattleParticipant local, int tickRate,
            out string title, out string summary, out string[] rows, out string[] stats)
        {
            if (match.Phase == BattleMatchPhase.Cancelled)
            {
                title = "本场取消";
                summary = "本场未产生正式成绩。";
                rows = stats = new string[0];
                return;
            }

            title = local?.IsChampion == true ? "胜利" : "比赛结束";
            summary = local == null ? "本场已结束"
                : $"第 {local.Rank} 名 · 击杀 {local.Kills} · 有效伤害 {Fix64.FromRaw(local.DamageRaw).ToFloat():0.#}";
            var ranking = (BattleParticipant[])match.Participants.Clone();
            Array.Sort(ranking, RankingComparer.Instance);
            rows = new string[ranking.Length];
            stats = new string[ranking.Length];
            for (int i = 0; i < ranking.Length; i++)
            {
                BattleParticipant participant = ranking[i];
                long lastFrame = participant.EliminationFrame != 0 ? participant.EliminationFrame : match.EndFrame;
                string status = participant.IsChampion ? " 获胜"
                    : participant.Status == BattleParticipantStatus.Forfeited ? " 弃权" : string.Empty;
                var name = new StringInfo(PlayerName(participant));
                string shortName = name.LengthInTextElements > 12 ? name.SubstringByTextElements(0, 12) + "…" : name.String;
                rows[i] = $"{participant.Rank:00}    {shortName}{status}";
                stats[i] = $"{participant.Kills}<pos=30%>{Fix64.FromRaw(participant.DamageRaw).ToFloat():0.#}<pos=68%>{FormatTime(lastFrame - match.StartFrame, tickRate)}";
            }
        }

        public static string PlayerName(BattleParticipant participant)
            => string.IsNullOrWhiteSpace(participant.Name) ? $"玩家 {participant.PlayerId}" : participant.Name;

        public static string FormatTime(long frames, int tickRate)
        {
            long seconds = Math.Max(0, frames) / tickRate;
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
