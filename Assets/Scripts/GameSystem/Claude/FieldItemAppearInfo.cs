namespace ClaudeScript
{
    /// <summary>필드 아이템 종류. 스케줄러마다 하나를 정한다. (2026-12-26)</summary>
    public enum FieldItemCategory : byte
    {
        Weapon, // 무기 Pickup
        Item,   // 무기가 아닌 아이템(회복, 공격력 증가 등, 나중 작업)
    }

    /// <summary>
    /// GameClient.FieldItemsAppeared로 UI에 넘기는 등장 알림 데이터. (claude/FieldItemAppearUIRequest.md)
    /// 등장 연출이 끝나 주울 수 있게 된 순간에 온다. 줍기에는 오지 않는다.
    /// </summary>
    public readonly struct FieldItemAppearInfo
    {
        public readonly FieldItemCategory Category;
        public readonly int AppearedCount; // 이번에 주울 수 있게 된 수
        public readonly int FieldTotal;    // 지금 필드에 있는 같은 종류의 총 수(등장 중인 것 포함)

        public FieldItemAppearInfo(FieldItemCategory category, int appearedCount, int fieldTotal)
        {
            Category = category;
            AppearedCount = appearedCount;
            FieldTotal = fieldTotal;
        }

        public override string ToString()
        {
            return $"{Category} +{AppearedCount} (field {FieldTotal})";
        }
    }
}
