namespace Refraction.Logic.Actor
{
    /// <summary>Boss 在编辑器里对着调的几个半径：Scene 按它们画圈，逻辑只读，不进配置</summary>
    public readonly struct FlylzRange
    {
        public readonly float Dash;

        public readonly float Slash;

        public readonly float Fan;

        public readonly float Blink;

        public readonly float Summon;

        public readonly float SummonRadius;

        public readonly float Ideal;

        public FlylzRange(float dash, float slash, float fan, float blink, float summon, float summonRadius, float ideal)
        {
            Dash = dash;
            Slash = slash;
            Fan = fan;
            Blink = blink;
            Summon = summon;
            SummonRadius = summonRadius;
            Ideal = ideal;
        }
    }
}
