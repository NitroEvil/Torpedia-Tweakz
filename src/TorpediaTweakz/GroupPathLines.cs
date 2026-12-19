using System.Reflection;
using Brutal.ImGuiApi;
using Torpedia;
using Torpedia.Ui;

namespace TorpediaTweakz;

/// <summary>
/// Route lines for the members of a crew group. The game keeps and draws a single line, for its one selected
/// sailor, so each member gets a line object of the game's own kind, drawn by the game's own renderer.
/// </summary>
internal static class GroupPathLines
{
    private const BindingFlags _hidden = BindingFlags.NonPublic | BindingFlags.Static;

    private static readonly Type _line = typeof(CrewPathLine).GetNestedType("Line", BindingFlags.NonPublic)!;
    private static readonly MethodInfo _holds = _line.GetMethod("Holds")!;
    private static readonly MethodInfo _take = _line.GetMethod("Take")!;
    private static readonly MethodInfo _touchesGone = _line.GetMethod("TouchesGone")!;
    private static readonly MethodInfo _draw =
        typeof(CrewPathLine).GetMethod("Draw", _hidden, [typeof(ImDrawListPtr), _line, typeof(HudStyleSettingsDef)])!;
    private static readonly FieldInfo _index = _line.GetField("Index")!;
    private static readonly FieldInfo _from = _line.GetField("From")!;
    private static readonly FieldInfo _front = _line.GetField("Front")!;
    private static readonly FieldInfo _alpha = _line.GetField("Alpha")!;
    private static readonly Dictionary<Human, object> _lines = [];

    internal static void Draw(List<Thing> group)
    {
        if (group.Count == 0 || !GameSettings.Current.ShowDebugPath)
        {
            _lines.Clear();
            return;
        }
        HudStyleSettingsDef style = HudStyleSettingsDef.Current;
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        foreach (Thing thing in group)
        {
            if (thing is not Human human || human.IsInFogOfWar())
            {
                continue;
            }
            AgentPath path = human.CombinedPath;
            if (human.PathIndex < 0 || human.PathIndex >= path.Count)
            {
                continue;
            }
            if (!_lines.TryGetValue(human, out object? line))
            {
                _lines[human] = line = Activator.CreateInstance(_line)!;
            }
            if (!(bool)_holds.Invoke(line, [path, human.AppliedPathRequest])!)
            {
                _take.Invoke(line, [human, path]);
            }
            if ((bool)_touchesGone.Invoke(line, null)!)
            {
                continue;
            }
            // Shown whole and opaque at once: the game's lay-out and fade animation belongs to its single line.
            _index.SetValue(line, human.PathIndex);
            _from.SetValue(line, -1);
            _front.SetValue(line, path.Count - 1 + style.PathLineLeadCells);
            _alpha.SetValue(line, 1f);
            _draw.Invoke(null, [list, line, style]);
        }
    }
}
