namespace ListenUp.Domain;

public static class PracticePlaybackRates
{
    public static readonly float[] Allowed = [0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f];

    public static int IndexOfRateOrClosest(float rate)
    {
        var best = 0;
        var bestDist = float.MaxValue;
        for (var i = 0; i < Allowed.Length; i++)
        {
            var d = Math.Abs(Allowed[i] - rate);
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
            }
        }

        return best;
    }
}
