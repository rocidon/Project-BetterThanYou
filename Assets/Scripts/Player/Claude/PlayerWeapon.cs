using UnityEngine;

namespace ClaudeScript
{
    // 무기 Prefab 루트에 붙는다. 무기의 공격 값(DataSet)을 Holder에 알려 주는 것만 한다 (리팩토링 2단계, 2026-12-24).
    // 판정 추적은 Player의 AttackTracker가 하고, 무기로 치는 공격(AttackPart.Weapon)의 판정 모양은 같은 오브젝트의 AttackTrackPoint이다.
    // 모델(MeshFilter, MeshRenderer)도 같은 Prefab에 둔다. 맨손(UnarmedWeapon)은 모델과 판정 모양이 없는 무기이다.
    public class PlayerWeapon : MonoBehaviour
    {
        [SerializeField] private WeaponDataSet dataSet; // 반드시 넣는다
        [SerializeField] private GameObject leftHandModel; // 왼손에 붙일 모델 (이 Prefab의 자식, 양손 글러브). Holder가 장착할 때 왼손 슬롯으로 옮긴다 (2026-12-25)

        [Header("Left hand grip (2026-12-27)")]
        [SerializeField] private bool useLeftHandGrip = false; // 켜면 왼손으로 옮길 때(OnSwapWeaponToLeftHand) 아래 자세로 왼손 슬롯에 붙인다. 끄면 옮기는 순간의 각도 그대로
        [SerializeField] private Vector3 leftHandGripPosition = Vector3.zero; // 왼손 슬롯(LWeaponSlot) 기준 위치
        [SerializeField] private Vector3 leftHandGripRotation = Vector3.zero; // 왼손 슬롯 기준 회전 (오일러, 도)

        public WeaponDataSet DataSet { get { return dataSet; } }
        public bool UseLeftHandGrip { get { return useLeftHandGrip; } }
        public Vector3 LeftHandGripPosition { get { return leftHandGripPosition; } }
        public Quaternion LeftHandGripRotation { get { return Quaternion.Euler(leftHandGripRotation); } }
        public GameObject LeftHandModel { get { return leftHandModel; } }
    }
}
