using System.Text.RegularExpressions;
using TUnit.Core.Interfaces;

namespace TorpediaTweakz.InGameTests;

/// <summary>
/// One run of the game with Tweakz installed, driven through its console. Its output is also kept in run/ingame.log
/// beside the tests.
/// </summary>
public sealed partial class GameSession : IAsyncInitializer, IAsyncDisposable
{
    public const string World = "Tweakz Refuel";

    /// <summary>
    /// Ends when the game has closed, whoever closed it.
    /// </summary>
    public Task Closed => _output;

    public async Task InitializeAsync()
    {
        Deploy();
        Start();
        await WaitFor("menu on screen", 0, 60);
        await Send("autosave off");
    }

    /// <summary>
    /// Loads and unpauses a world. The game refuses either command while it is busy, so each is repeated until it works.
    /// </summary>
    public async Task Load(string world)
    {
        await SendUntil($"load {world} head", "loaded game", 10, 12);
        await SendUntil("paused off", "unpaused", 1, 30);
    }

    /// <summary>
    /// Asks for the generator's state until it matches.
    /// </summary>
    public Task WaitForGenerator(string state, int seconds) => SendUntil("tweakzgenerator", $"generator: .*{state}", 1, seconds);

    public async Task<Match> Ask(string command, string pattern, int seconds = 10)
    {
        int from = Mark();
        await Send(command);
        return await WaitFor(pattern, from, seconds);
    }

    public async ValueTask DisposeAsync()
    {
        if (_game is null)
        {
            return;
        }
        if (!_output.IsCompleted)
        {
            await Send("quit");
            await _output.WaitAsync(TimeSpan.FromSeconds(30));
        }
        _game.Dispose();
    }
}
