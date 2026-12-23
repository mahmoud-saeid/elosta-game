// city_map from main.gd, rebuilt from the exported world geometry and his literals.
// Rects are [x0, z0, w, d] in Godot coordinates (z unflipped), as his draw_map uses them.
public static class CityMapData
{
    public static readonly float[][] water = {
        new[] { -150.00f, -136.00f, 220.00f, 44.00f },
        new[] { -150.00f, -190.00f, 220.00f, 54.00f },
        new[] { -236.00f, -190.00f, 86.00f, 98.00f },   // 1.5: on west, under the desert road
    };

    public static readonly float[][] blocks = {
        new[] { -56.70f, -76.50f, 17.39f, 11.00f },
        new[] { -76.94f, -76.50f, 13.88f, 11.00f },
        new[] { -121.79f, -76.50f, 15.59f, 11.00f },
        new[] { -143.58f, -76.50f, 15.16f, 11.00f },
        new[] { -167.01f, -76.50f, 18.03f, 11.00f },
        new[] { -186.63f, -76.50f, 13.25f, 11.00f },
        new[] { -211.10f, -76.50f, 18.21f, 11.00f },
        new[] { 40.19f, -76.50f, 15.63f, 11.00f },
        new[] { 61.19f, -76.50f, 17.62f, 11.00f },
        new[] { 84.59f, -76.50f, 14.81f, 11.00f },
        new[] { 149.64f, -76.50f, 16.73f, 11.00f },
        new[] { 172.63f, -76.50f, 14.73f, 11.00f },
        new[] { 193.22f, -76.50f, 17.56f, 11.00f },
        new[] { 84.00f, -244.00f, 14.00f, 36.00f },
        new[] { 102.00f, -244.00f, 14.00f, 36.00f },
        new[] { 85.00f, -272.00f, 10.00f, 20.00f },
        new[] { 108.00f, -260.00f, 30.00f, 12.00f },
    };

    public static readonly float[][] roads = {
        new[] { -6.00f, -77.00f, 12.00f, 154.00f },
        new[] { -24.00f, -98.00f, 48.00f, 30.00f },
        new[] { -206.00f, -91.00f, 412.00f, 14.00f },
        new[] { -8.00f, -137.00f, 16.00f, 46.00f },
        new[] { -203.00f, -253.00f, 14.00f, 170.00f },
        new[] { -200.00f, -218.00f, 100.00f, 12.00f },
        new[] { 124.00f, -104.00f, 12.00f, 24.00f },
        new[] { -45.00f, -144.00f, 90.00f, 8.00f },
        new[] { -45.00f, -188.00f, 90.00f, 8.00f },
        new[] { -50.00f, -184.00f, 8.00f, 44.00f },
        new[] { 42.00f, -184.00f, 8.00f, 44.00f },
        new[] { 182.00f, -288.00f, 16.00f, 76.00f },
    };

    // the landmarks as the maps draw them, Godot coordinates (z unflipped), where WorldBuilder places
    // the Blender models: each pyramid's centre and half its side, the tower's centre, and the
    // Sphinx's centre with half its length (east-west) and half its width
    public static readonly float[][] pyramids = {
        new[] { -150f, -256f, 26f }, new[] { -92f, -252f, 23f }, new[] { -212f, -271f, 14f } };
    public static readonly float[] tower = { 0f, -160f };
    public static readonly float[] sphinx = { -74f, -220f, 10.5f, 3.4f };

    public static readonly string[] markNames = { "برج القاهرة", "باب زويلة", "القلعة", "الأهرامات" };
    public static readonly float[][] markPos = { new[] { 0.0f, -160.0f }, new[] { -96.0f, -84.0f }, new[] { 130.0f, -140.0f }, new[] { -150.0f, -256.0f } };
    public static readonly float[][] markCol = { new[] { 0.98f, 0.72f, 0.28f }, new[] { 0.85f, 0.78f, 0.55f }, new[] { 0.9f, 0.9f, 0.95f }, new[] { 0.95f, 0.85f, 0.5f } };
}
