using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 공격 클립의 골반 Yaw 를 기준 모델로 단독(전신) 재생하여 <see cref="AttackPelvisYawData"/> 에 굽는 에디터 도구.
    /// </summary>
    public class AttackPelvisYawBakerWindow : EditorWindow
    {
        private const string DefaultModelPath = "Assets/Model/Player/Y Bot (1).fbx";
        private const string DefaultDataFolder = "Assets/GameData/Claude/Animation";

        [SerializeField] private AttackPelvisYawData data;
        [SerializeField] private GameObject referenceModel;
        [SerializeField] private int sampleRate = 60;

        private Vector2 scroll;

        [MenuItem("Tools/Claude/Attack Pelvis Yaw Baker")]
        private static void Open()
        {
            GetWindow<AttackPelvisYawBakerWindow>("골반 Yaw 굽기");
        }

        private void OnEnable()
        {
            if (referenceModel == null)
            {
                referenceModel = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultModelPath);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "상체 레이어에서 사라지는 공격 클립 본래의 골반 회전을 미리 구워 둡니다.\n" +
                "1. 데이터 에셋을 지정하거나 새로 만듭니다.\n" +
                "2. 공격 클립(또는 클립이 든 FBX)을 아래 영역에 끌어다 놓거나 선택 후 '선택한 클립 추가'를 누릅니다.\n" +
                "3. '모두 굽기' 또는 '안 구운 것만 굽기'를 누릅니다.\n" +
                "완성된 데이터는 UpperBodyFacingCorrector 의 Pelvis Yaw Data 에 지정합니다.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            data = (AttackPelvisYawData)EditorGUILayout.ObjectField("데이터 에셋", data, typeof(AttackPelvisYawData), false);
            if (GUILayout.Button("새 데이터 에셋 만들기", GUILayout.Width(150f)))
            {
                CreateDataAsset();
            }
            EditorGUILayout.EndHorizontal();

            referenceModel = (GameObject)EditorGUILayout.ObjectField("기준 모델 (Humanoid)", referenceModel, typeof(GameObject), false);
            sampleRate = Mathf.Max(1, EditorGUILayout.IntField("샘플링 레이트 (fps)", sampleRate));

            string modelError = ValidateModel(referenceModel);
            if (modelError != null)
            {
                EditorGUILayout.HelpBox(modelError, MessageType.Warning);
            }

            if (data == null)
            {
                EditorGUILayout.HelpBox("데이터 에셋을 지정하세요.", MessageType.Warning);
                return;
            }

            EditorGUILayout.Space();
            DrawDropArea();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("선택한 클립 추가"))
            {
                AddClips(Selection.objects);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("항목 (" + data.Entries.Count + ")", EditorStyles.boldLabel);
            DrawEntries();

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(modelError != null))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("모두 굽기", GUILayout.Height(28f)))
                {
                    BakeEntries(false);
                }
                if (GUILayout.Button("안 구운 것만 굽기", GUILayout.Height(28f)))
                {
                    BakeEntries(true);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawDropArea()
        {
            Rect area = GUILayoutUtility.GetRect(0f, 50f, GUILayout.ExpandWidth(true));
            GUI.Box(area, "여기에 AnimationClip 또는 FBX 를 끌어다 놓으세요", EditorStyles.helpBox);

            Event evt = Event.current;
            if (!area.Contains(evt.mousePosition))
            {
                return;
            }

            if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (evt.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    AddClips(DragAndDrop.objectReferences);
                }
                evt.Use();
            }
        }

        private void DrawEntries()
        {
            List<AttackPelvisYawData.Entry> entries = data.Entries;
            int removeIndex = -1;

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < entries.Count; i++)
            {
                AttackPelvisYawData.Entry e = entries[i];
                EditorGUILayout.BeginHorizontal();

                EditorGUI.BeginChangeCheck();
                AnimationClip clip = (AnimationClip)EditorGUILayout.ObjectField(e.clip, typeof(AnimationClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(data, "골반 Yaw 클립 변경");
                    e.clip = clip;
                    e.pelvisYaw = null;
                    e.bakedFrom = null;
                    MarkChanged();
                }

                string status = (e.pelvisYaw != null && e.pelvisYaw.length > 0) ? ("키 " + e.pelvisYaw.length + "개") : "미굽기";
                EditorGUILayout.LabelField(status, GUILayout.Width(70f));

                if (GUILayout.Button("삭제", GUILayout.Width(45f)))
                {
                    removeIndex = i;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            if (removeIndex >= 0)
            {
                Undo.RecordObject(data, "골반 Yaw 항목 삭제");
                entries.RemoveAt(removeIndex);
                MarkChanged();
            }
        }

        private void CreateDataAsset()
        {
            EnsureFolder(DefaultDataFolder);
            string path = EditorUtility.SaveFilePanelInProject("골반 Yaw 데이터 만들기", "AttackPelvisYawData", "asset", "저장할 위치를 선택하세요.", DefaultDataFolder);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            AttackPelvisYawData asset = CreateInstance<AttackPelvisYawData>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            data = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private void AddClips(Object[] objects)
        {
            if (data == null || objects == null)
            {
                return;
            }

            List<AnimationClip> clips = new List<AnimationClip>();
            foreach (Object obj in objects)
            {
                CollectClips(obj, clips);
            }

            HashSet<AnimationClip> existing = new HashSet<AnimationClip>();
            foreach (AttackPelvisYawData.Entry e in data.Entries)
            {
                if (e != null && e.clip != null)
                {
                    existing.Add(e.clip);
                }
            }

            int added = 0;
            Undo.RecordObject(data, "골반 Yaw 클립 추가");
            foreach (AnimationClip clip in clips)
            {
                if (!existing.Add(clip))
                {
                    continue;
                }

                data.Entries.Add(new AttackPelvisYawData.Entry { clip = clip });
                added++;
            }

            if (added > 0)
            {
                MarkChanged();
            }

            Debug.Log("[AttackPelvisYawBaker] 클립 " + added + "개 추가 (중복 " + (clips.Count - added) + "개 제외)");
        }

        private static void CollectClips(Object obj, List<AnimationClip> result)
        {
            AnimationClip clip = obj as AnimationClip;
            if (clip != null)
            {
                if (!clip.name.StartsWith("__preview") && !result.Contains(clip))
                {
                    result.Add(clip);
                }
                return;
            }

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                AnimationClip c = sub as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview") && !result.Contains(c))
                {
                    result.Add(c);
                }
            }
        }

        private void BakeEntries(bool onlyUnbaked)
        {
            if (data == null || ValidateModel(referenceModel) != null)
            {
                return;
            }

            string modelPath = AssetDatabase.GetAssetPath(referenceModel);
            StringBuilder summary = new StringBuilder();
            int count = 0;

            Undo.RecordObject(data, "골반 Yaw 굽기");
            try
            {
                List<AttackPelvisYawData.Entry> entries = data.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    AttackPelvisYawData.Entry e = entries[i];
                    if (e == null || e.clip == null)
                    {
                        continue;
                    }

                    if (onlyUnbaked && e.pelvisYaw != null && e.pelvisYaw.length > 0)
                    {
                        continue;
                    }

                    EditorUtility.DisplayProgressBar("골반 Yaw 굽기", e.clip.name, (float)i / entries.Count);

                    AnimationCurve curve = BakePelvisYaw(e.clip, referenceModel, sampleRate);
                    if (curve == null)
                    {
                        continue;
                    }

                    e.pelvisYaw = curve;
                    e.bakedFrom = modelPath;
                    count++;

                    float min = float.MaxValue;
                    float max = float.MinValue;
                    foreach (Keyframe k in curve.keys)
                    {
                        min = Mathf.Min(min, k.value);
                        max = Mathf.Max(max, k.value);
                    }

                    summary.AppendLine(e.clip.name + " (" + e.clip.length.ToString("F2") + "초) : " + min.ToString("F1") + "° ~ " + max.ToString("F1") + "°");
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            MarkChanged();

            string message = count == 0 ? "구운 클립이 없습니다." : ("클립 " + count + "개를 구웠습니다.\n\n" + summary);
            Debug.Log("[AttackPelvisYawBaker] " + message);
            EditorUtility.DisplayDialog("골반 Yaw 굽기 완료", message, "확인");
        }

        private void MarkChanged()
        {
            data.InvalidateCache();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        private static string ValidateModel(GameObject model)
        {
            if (model == null)
            {
                return "기준 모델을 지정하세요.";
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                return "기준 모델은 Humanoid Avatar 를 가진 Animator 가 있어야 합니다.";
            }

            return null;
        }

        /// <summary>
        /// 클립을 기준 모델에 단독(전신)으로 재생하며 캐릭터 정면 기준 골반 Yaw 를 샘플링한다.
        /// </summary>
        /// <param name="clip">굽을 클립.</param>
        /// <param name="referenceModel">Humanoid 기준 모델 (에셋).</param>
        /// <param name="sampleRate">초당 샘플 수. 마지막 프레임도 포함한다.</param>
        /// <returns>x = 정규화 시간(0~1), y = 골반 Yaw(도, 펼친 값) 곡선. 실패 시 null.</returns>
        public static AnimationCurve BakePelvisYaw(AnimationClip clip, GameObject referenceModel, int sampleRate)
        {
            if (clip == null || ValidateModel(referenceModel) != null)
            {
                Debug.LogWarning("[AttackPelvisYawBaker] 클립 또는 기준 모델이 올바르지 않습니다.");
                return null;
            }

            sampleRate = Mathf.Max(1, sampleRate);

            GameObject instance = null;
            AnimatorController controller = null;
            AnimatorStateMachine stateMachine = null;
            AnimatorState state = null;

            try
            {
                instance = (GameObject)Instantiate(referenceModel);
                instance.hideFlags = HideFlags.HideAndDontSave;
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                Animator animator = instance.GetComponent<Animator>();
                // 에디터 모드에서 포즈가 갱신되도록 반드시 AlwaysAnimate 로 설정한다.
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;

                // 저장하지 않는 메모리 전용 컨트롤러로 클립을 전신 단독 재생한다.
                controller = new AnimatorController();
                controller.hideFlags = HideFlags.HideAndDontSave;
                controller.AddLayer("Bake");
                stateMachine = controller.layers[0].stateMachine;
                state = stateMachine.AddState("Clip");
                state.motion = clip;

                animator.runtimeAnimatorController = controller;
                animator.Rebind();
                animator.Update(0f);

                Transform root = instance.transform;
                Transform leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (leftUpperLeg == null || rightUpperLeg == null)
                {
                    Debug.LogWarning("[AttackPelvisYawBaker] 기준 모델에서 UpperLeg 본을 찾을 수 없습니다.");
                    return null;
                }

                float length = clip.length;
                int frameCount = Mathf.Max(1, Mathf.CeilToInt(length * sampleRate - 0.001f));
                AnimationCurve curve = new AnimationCurve();
                float previous = 0f;
                float unwrapped = 0f;

                for (int i = 0; i <= frameCount; i++)
                {
                    float normalized = length > 0f ? Mathf.Min(1f, (float)i / sampleRate / length) : (float)i / frameCount;
                    animator.Play(0, 0, normalized);
                    animator.Update(0f);

                    Vector3 up = root.up;
                    Vector3 hipLine = Vector3.ProjectOnPlane(rightUpperLeg.position - leftUpperLeg.position, up);
                    float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(root.right, up), hipLine, up);

                    // ±180 경계에서 값이 튀지 않도록 이전 샘플 기준으로 누적한다.
                    unwrapped = i == 0 ? yaw : unwrapped + Mathf.DeltaAngle(previous, yaw);
                    previous = yaw;

                    curve.AddKey(new Keyframe(normalized, unwrapped));
                }

                for (int i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }

                return curve;
            }
            finally
            {
                if (instance != null)
                {
                    DestroyImmediate(instance);
                }
                if (state != null)
                {
                    DestroyImmediate(state);
                }
                if (stateMachine != null)
                {
                    DestroyImmediate(stateMachine);
                }
                if (controller != null)
                {
                    DestroyImmediate(controller);
                }
            }
        }
    }
}
