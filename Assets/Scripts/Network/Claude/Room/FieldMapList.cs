using System;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Room에서 고를 수 있는 Field 맵 목록 (2026-12-29, claude/RoomSystem.md).
    /// 맵을 늘리려면 한 줄 추가하고, 그 Scene을 빌드 목록에 넣는다. 순서가 Room의 맵 번호(동기화 값)이다.
    /// </summary>
    [CreateAssetMenu(menuName = "Claude/Field Map List", fileName = "FieldMapList")]
    public class FieldMapList : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("빌드 목록에 있는 Scene 이름 (예: ProtoField)")]
            public string sceneName;
            [Tooltip("Room 화면에 보일 이름. 비우면 Scene 이름")]
            public string displayName;
            [Tooltip("Room 화면 미리보기 그림 (선택)")]
            public Sprite preview;

            public string DisplayName { get { return string.IsNullOrEmpty(displayName) ? sceneName : displayName; } }
        }

        [SerializeField] private Entry[] maps;

        public int Count { get { return maps != null ? maps.Length : 0; } }

        /// <summary>index의 맵. 범위 밖이면 null.</summary>
        public Entry Get(int index)
        {
            return maps != null && index >= 0 && index < maps.Length ? maps[index] : null;
        }
    }
}
