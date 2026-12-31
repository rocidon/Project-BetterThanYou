using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

namespace ClaudeScript
{
    /// <summary>
    /// 에디터 테스트용. Tools > Claude > Relay In Editor 로 RELAY_IN_EDITOR 정의 기호를 켜고 끈다.
    /// 켜면 에디터(MPPM 포함)에서도 Title이 Relay로 접속하고, 끄면 LAN 방 코드로 접속한다. 빌드는 항상 Relay이다.
    /// 기호는 Standalone Player Settings에 저장되므로 평소에는 꺼 둔다. (EntrySystem.md 참고)
    /// </summary>
    public static class RelayInEditorMenu
    {
        private const string MenuPath = "Tools/Claude/Relay In Editor";
        private const string Symbol = "RELAY_IN_EDITOR";

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            var target = NamedBuildTarget.Standalone;
            var symbols = new List<string>(PlayerSettings.GetScriptingDefineSymbols(target).Split(';'));
            symbols.RemoveAll(string.IsNullOrWhiteSpace);
            bool enable = !symbols.Contains(Symbol);
            if (enable)
            {
                symbols.Add(Symbol);
            }
            else
            {
                symbols.Remove(Symbol);
            }
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
            UnityEngine.Debug.Log($"[Entry] Relay In Editor: {(enable ? "켜짐 (에디터도 Relay)" : "꺼짐 (에디터는 LAN 방 코드)")}. 다시 컴파일됩니다.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            bool enabled = System.Array.IndexOf(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Split(';'), Symbol) >= 0;
            Menu.SetChecked(MenuPath, enabled);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
