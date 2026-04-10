using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace ListenUp.Domain;

public static class PracticeProfileValidation
{
    public static bool TryBuild(
        Guid id,
        string name,
        IReadOnlyList<PracticePhase> phases,
        [NotNullWhen(true)] out PracticeProfile? profile,
        [NotNullWhen(false)] out string? error)
    {
        profile = null;
        error = null;

        var n = name?.Trim() ?? "";
        if (n.Length == 0)
        {
            error = "练习模式名称不能为空。";
            return false;
        }

        if (phases == null || phases.Count == 0)
        {
            error = "至少需要一个阶段。";
            return false;
        }

        for (var i = 0; i < phases.Count; i++)
        {
            var p = phases[i];
            if (!PracticePlaybackRates.Allowed.Contains(p.PlaybackRate))
            {
                error = $"阶段 {i + 1} 的播放速率不在允许范围内。";
                return false;
            }
        }

        profile = new PracticeProfile(id, n, phases.ToList());
        return true;
    }
}
