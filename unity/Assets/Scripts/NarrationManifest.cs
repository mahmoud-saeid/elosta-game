using System.Text;

namespace Elosta
{
    // Every narration moment the game will ask for, in one place, so the script can be written
    // against a list the game prints itself instead of against someone's memory of the code.
    // BuildAndroid writes this out to narration_events.txt at build time.
    public static class NarrationManifest
    {
        // free play, outside any mission; the clip name is the event name
        public static readonly string[][] FreePlay = {
            new[] { "taxi_called", "taxi_called" },
            new[] { "taxi_arrived", "taxi_arrived" },
            new[] { "taxi_ride_started", "taxi_ride_started" },
            new[] { "heat_rose", "heat_rose" },
            new[] { "arrest", "arrest" },
        };

        public static string FreePlayClip(string ev)
        {
            for (int i = 0; i < FreePlay.Length; i++)
                if (FreePlay[i][0] == ev) return FreePlay[i][1];
            return null;
        }

        static string EventName(string key)
        {
            if (key == "start") return "mission_started";
            if (key == "pickup") return "fare_picked_up";
            if (key == "drop") return "fare_dropped";
            if (key == "fail") return "mission_failed";
            return key;
        }

        public static string Text()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Narration events this build asks for.");
            sb.AppendLine("# event<TAB>clip name<TAB>where");
            sb.AppendLine("# A clip name with no file in Assets/Resources/Narration/ plays nothing.");
            sb.AppendLine();
            var t = MissionSystem.MissionNarrTable;
            for (int m = 0; m < t.Length; m++)
            {
                var row = t[m];
                for (int i = 0; i + 1 < row.Length; i += 2)
                    sb.AppendLine(EventName(row[i]) + "\t" + row[i + 1] + "\tmission " + (m + 1));
            }
            for (int i = 0; i < FreePlay.Length; i++)
                sb.AppendLine(FreePlay[i][0] + "\t" + FreePlay[i][1] + "\tfree play");
            return sb.ToString();
        }

        public static string WriteTo(string path)
        {
            System.IO.File.WriteAllText(path, Text());
            return path;
        }
    }
}
