namespace ApplicationCore
{
    public enum LaunchMode
    {
        Menu,
        Raid,
        TestScenario,
        Hideout,
        Arena,
        TestFight,
    }

    public struct LaunchOptions
    {
        public LaunchMode Mode;
        public string LevelId;

        public static LaunchOptions DefaultRaid(string levelId = "test_level")
        {
            return new LaunchOptions
            {
                Mode = LaunchMode.Raid,
                LevelId = levelId,
            };
        }

        public static LaunchOptions Menu()
        {
            return new LaunchOptions
            {
                Mode = LaunchMode.Menu,
                LevelId = null,
            };
        }

        public static LaunchOptions Arena()
        {
            return new LaunchOptions
            {
                Mode = LaunchMode.Arena,
                LevelId = Constants.ArenaConstants.LevelId,
            };
        }

        public static LaunchOptions TestFight()
        {
            return new LaunchOptions
            {
                Mode = LaunchMode.TestFight,
                LevelId = Constants.MapIds.BossTestLevelId,
            };
        }

        public static LaunchOptions Hideout()
        {
            return new LaunchOptions
            {
                Mode = LaunchMode.Hideout,
                LevelId = null,
            };
        }
    }
}
