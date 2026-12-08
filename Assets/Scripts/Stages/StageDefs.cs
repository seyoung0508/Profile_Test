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
            new StageDef { Number = 1, Name = "WASTELAND", Subtitle = "Sun-scorched desert of thorns", Boss = EnemyDefs.BossCactus },
            new StageDef { Number = 2, Name = "ABANDONED FOREST", Subtitle = "Where the Lord of the Mountain hunts", Boss = EnemyDefs.BossTiger },
            new StageDef { Number = 3, Name = "ALIEN PLANET", Subtitle = "Something with too many legs is waiting", Boss = EnemyDefs.BossAlien },
        };
    }
}
