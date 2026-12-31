namespace ClaudeScript
{
    /// <summary>매치 결과. 로컬 Client 기준이다. (claude/MatchResultUIRequest.md)</summary>
    public enum MatchOutcome
    {
        Win,
        Lose,
        NoWinner, // 우승자를 정하지 못함(상대를 찾지 못한 경우, 시간 종료 때 HP가 같은 무승부)
    }

    /// <summary>결과가 나온 이유.</summary>
    public enum MatchResultReason
    {
        Normal,       // 서버(Ruler)가 판정한 결과. HP 0과 Client 이탈이 여기에 들어간다
        OpponentLeft, // Host가 나가 Client가 스스로 판정한 결과. 이 뒤에 ReturningToTitle이 온다
        TimeUp,       // 라운드 시간 종료. 서버가 HP를 비교해 판정했다(같으면 Outcome은 NoWinner = 무승부) (2026-12-26)
        Fall,         // 낙사. 떨어진 쪽이 그 라운드 패배 (2026-12-30)
    }

    /// <summary>GameClient.MatchResultReceived로 UI에 넘기는 결과 데이터.</summary>
    public readonly struct MatchResultInfo
    {
        public readonly MatchOutcome Outcome;
        public readonly MatchResultReason Reason;

        // 라운드 (2026-12-29, GameMatchRuler.md "라운드"). 기존 생성자로 만들면 IsFinal = true, 점수 0
        /// <summary>매치(여러 라운드)가 끝난 결과인지. false면 라운드 결과이고 곧 다음 라운드가 시작된다.</summary>
        public readonly bool IsFinal;
        /// <summary>IsFinal일 때 매치 결과(로컬 기준). 라운드 결과일 때는 Outcome과 같다.</summary>
        public readonly MatchOutcome MatchOutcome;
        /// <summary>끝난 라운드 번호(1부터).</summary>
        public readonly int Round;
        /// <summary>이 결과까지 반영한 자리 0, 1의 이긴 판 수.</summary>
        public readonly int Seat0Wins;
        public readonly int Seat1Wins;

        public MatchResultInfo(MatchOutcome outcome, MatchResultReason reason)
            : this(outcome, reason, true, outcome, 0, 0, 0)
        {
        }

        public MatchResultInfo(MatchOutcome outcome, MatchResultReason reason, bool isFinal, MatchOutcome matchOutcome, int round, int seat0Wins, int seat1Wins)
        {
            Outcome = outcome;
            Reason = reason;
            IsFinal = isFinal;
            MatchOutcome = matchOutcome;
            Round = round;
            Seat0Wins = seat0Wins;
            Seat1Wins = seat1Wins;
        }

        public override string ToString()
        {
            string round = Reason == MatchResultReason.Normal ? Outcome.ToString() : $"{Outcome} ({Reason})";
            return IsFinal ? $"{round} / Match {MatchOutcome} ({Seat0Wins}:{Seat1Wins})" : $"{round} / Round {Round} ({Seat0Wins}:{Seat1Wins})";
        }
    }
}
