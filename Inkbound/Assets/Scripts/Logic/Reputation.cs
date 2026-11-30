namespace Inkbound
{
    public enum FantasyMood
    {
        Light,
        Neutral,
        Dark
    }

    public static class Reputation
    {
        public static string Derive(string genre, int sanity, int duality)
        {
            if (genre == "horror")
            {
                if (sanity > 80) return "The Unshaken";
                if (sanity > 60) return "The Rattled";
                if (sanity > 40) return "The Haunted";
                if (sanity > 20) return "Hollow-Eyed Wanderer";
                return "The Fractured";
            }
            if (duality > 30) return "Champion of Light";
            if (duality > 10) return "The Wavering";
            if (duality > -10) return "The Gray Wanderer";
            if (duality > -30) return "The Tainted";
            return "The Oathbreaker";
        }

        public static int HorrorStage(int sanity)
        {
            if (sanity > 80) return 0;
            if (sanity > 60) return 1;
            if (sanity > 40) return 2;
            if (sanity > 20) return 3;
            return 4;
        }

        public static FantasyMood Mood(int duality)
        {
            if (duality > 20) return FantasyMood.Light;
            if (duality < -20) return FantasyMood.Dark;
            return FantasyMood.Neutral;
        }
    }
}
