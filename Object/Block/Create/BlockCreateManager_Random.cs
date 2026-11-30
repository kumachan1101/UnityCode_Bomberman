using UnityEngine;

public class BlockCreateManager_Random : BlockCreateManager_CpuMode {
    public const int MinimumHalfFieldSize = 12;
    public const int MaximumHalfFieldSizeExclusive = 16;

    public static int ChooseHalfFieldSize() {
        return Random.Range(MinimumHalfFieldSize, MaximumHalfFieldSizeExclusive);
    }

    protected override void SetFieldRange() {
        // Keep the default battle spacious: 24x24 through 30x30 world cells.
        int width = ChooseHalfFieldSize();
        int height = ChooseHalfFieldSize();
        GameManager.SetFieldRange(width, height);
    }

}
