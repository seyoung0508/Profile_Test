namespace ProfileTest
{
    public sealed class StageDef
    {
        public int Number;
        public string Name;
        public string Subtitle;
        public EnemyDef Boss;
    }

    /// <summary>3 스테이지: 황야 → 버려진 숲 → 외계 행성. 맵 자체는 씬의 Stage{n} 루트(MapProps)에 있다.</summary>
    public static class StageDefs
    {
        public static readonly StageDef[] All =
        {
            new StageDef { Number = 1, Name = "황야", Subtitle = "태양에 달궈진 가시투성이 사막", Boss = EnemyDefs.BossCactus },
            new StageDef { Number = 2, Name = "버려진 숲", Subtitle = "산군이 사냥하는 숲", Boss = EnemyDefs.BossTiger },
            new StageDef { Number = 3, Name = "외계 행성", Subtitle = "다리가 너무 많은 무언가가 기다리고 있다", Boss = EnemyDefs.BossAlien },
        };
    }
}
