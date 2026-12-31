using System;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 무기 정보 UI(WeaponInfoUI)가 읽는 로컬 Player의 장착 무기 표시 데이터.
    /// UI는 이 인터페이스로 값을 읽고 변경 이벤트를 구독만 한다.
    /// 구현은 무기 담당이 맡는다(UISystem.md "데이터 연결 인계" 참고).
    /// </summary>
    public interface IReadOnlyWeaponDisplayData
    {
        /// <summary>화면에 표시할 무기 이름(영어). 비어 있으면 UI가 기본 문구를 표시한다.</summary>
        string WeaponName { get; }

        /// <summary>무기 아이콘. 없으면 null.</summary>
        Sprite WeaponIcon { get; }

        /// <summary>장착 무기가 바뀌면 발행한다.</summary>
        event Action WeaponChanged;

        /// <summary>무기 정보 UI의 AMMO 칸에 표시할 문자열 (무기 담당이 형식을 정한다, 2026-12-25).
        /// 투척 = "탄창/예비", 에너지·내구도 = "73%"(남은 % 정수 + 단위), 제한 없는 무기 = "-".</summary>
        string AmmoText { get; }

        /// <summary>AmmoText가 바뀔 때 발행한다 (모든 Client, 남은 수 NetworkVariable이 바뀔 때).</summary>
        event Action AmmoChanged;

        /// <summary>그 칸(AttackSlot)의 쿨타임이 남은 시간(초). 0이면 쓸 수 있다 (2026-12-27, 무기 담당).
        /// 끝나는 서버 시각만 동기화되고 각 화면이 계산하므로 매 프레임 읽는다.</summary>
        float GetCooldownRemaining(AttackSlot slot);

        /// <summary>그 칸의 쿨타임 전체 시간(초). 0이면 쿨타임이 없는 칸이다 (장착 무기의 DataSet 값).</summary>
        float GetCooldownDuration(AttackSlot slot);

        /// <summary>쿨타임이 시작되거나 초기화될 때 발행한다 (모든 Client). 무기를 바꾸면 WeaponChanged도 온다.</summary>
        event Action CooldownChanged;
    }
}
