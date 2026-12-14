using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

internal sealed record AxebotLook(string Skin, string Head, PaintJob Paint)
{
    internal static AxebotLook Local => new(SkinStore.Current, HeadStore.Current, PaintStore.Current);
    internal static readonly AxebotLook Factory = new("", "", new PaintJob());

    internal void Dress(AxebotRig rig)
    {
        rig.SetPaint(Paint);
        rig.SetHead(HeadStore.Card(Head));
        rig.SetSkin(SkinStore.Art(Skin));
    }
}

// Only equipped cosmetics travel. IDs index the fixed mod catalogs, never a player's unlocked subset.
// The native message bus supplies the sender. There is no player ID or file path in the payload.
internal struct AxebotLookMessage : INetMessage
{
    internal AxebotLook Look;
    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;

    public void Serialize(PacketWriter writer)
    {
        static ushort Hue(float value) => (ushort)MathF.Round(Math.Clamp(value, 0f, 1f) * ushort.MaxValue);
        writer.WriteByte((byte)(Array.IndexOf(SkinStore.Ids, Look.Skin) + 1));
        writer.WriteByte((byte)(Array.IndexOf(HeadStore.Ids, Look.Head) + 1));
        PaintJob paint = Look.Paint;
        writer.WriteUShort(Hue(paint.Outer));
        writer.WriteUShort(Hue(paint.Inner));
        writer.WriteUShort(Hue(paint.Head));
        writer.WriteUShort(Hue(paint.Arms));
        writer.WriteUShort(Hue(paint.Legs));
        writer.WriteBool(paint.Detail);
    }

    public void Deserialize(PacketReader reader)
    {
        string ReadId(string[] catalog)
        {
            int index = reader.ReadByte() - 1;
            return index >= 0 && index < catalog.Length ? catalog[index] : "";
        }
        float Hue() => reader.ReadUShort() / (float)ushort.MaxValue;
        Look = new AxebotLook(ReadId(SkinStore.Ids), ReadId(HeadStore.Ids), new PaintJob
        {
            Outer = Hue(), Inner = Hue(), Head = Hue(), Arms = Hue(), Legs = Hue(), Detail = reader.ReadBool()
        });
    }
}

/// <summary>One cosmetic cache per run. Keep it out of saves, gameplay RNG and synchronized choice IDs.</summary>
internal sealed class AppearanceSync(INetGameService net, IRunState run, RunLobby? lobby)
{
    private sealed record Binding(Player Player, Action<AxebotLook> Apply);
    private static AppearanceSync? _session;
    private readonly Dictionary<Player, AxebotLook> _remote = [];
    private readonly ConditionalWeakTable<Node, Binding> _figures = new();

    internal static bool Active => _session != null;

    internal static AxebotLook For(Player? player)
    {
        if (player == null || AxebotParty.IsLocal(player)) return AxebotLook.Local;
        return _session?._remote.GetValueOrDefault(player) ?? AxebotLook.Factory;
    }

    // A late announcement (notably on rejoin) must also repaint already-spawned figures.
    internal static void Bind(Node node, Player player, Action<AxebotLook> apply)
    {
        if (_session != null && !AxebotParty.IsLocal(player))
        {
            _session._figures.AddOrUpdate(node, new Binding(player, apply));
        }
        apply(For(player));
    }

    internal static void Publish() => _session?.Send();

    private void Send()
    {
        try
        {
            if (net.IsConnected && run.Players.Any(p => p.NetId == net.NetId && p.Character is AxebotCharacter))
                net.SendMessage(new AxebotLookMessage { Look = AxebotLook.Local });
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Could not send Axebot appearance: {ex.Message}");
        }
    }

    private void Receive(AxebotLookMessage message, ulong senderId)
    {
        if (senderId == net.NetId || message.Look == null
            || run.Players.FirstOrDefault(p => p.NetId == senderId) is not { Character: AxebotCharacter } player)
            return;

        _remote[player] = message.Look;
        foreach ((Node node, Binding binding) in _figures)
        {
            if (binding.Player != player || !GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            try { binding.Apply(message.Look); }
            catch (Exception ex) { MainFile.Logger.Warn($"Could not refresh Axebot appearance: {ex.Message}"); }
        }
    }

    private void OnRejoin(RunLobbyPlayer _) => Send();

    private static void Stop()
    {
        if (_session is not { } previous) return;
        _session = null;
        previous.Detach();
    }

    private void Detach()
    {
        if (lobby != null) lobby.PlayerRejoined -= OnRejoin;
        net.UnregisterMessageHandler<AxebotLookMessage>(Receive);
    }

    // Bind before Launch releases buffered messages, including on a restored multiplayer run.
    [HarmonyPatch(typeof(RunManager), "InitializeRunLobby")]
    private static class Register
    {
        private static void Postfix(RunManager __instance, INetGameService netService, RunState state)
        {
            Stop();
            if (netService.Type is not (NetGameType.Host or NetGameType.Client)
                || !state.Players.Any(p => p.Character is AxebotCharacter)) return;
            AppearanceSync session = new(netService, state, __instance.RunLobby);
            netService.RegisterMessageHandler<AxebotLookMessage>(session.Receive);
            if (__instance.RunLobby is { } current) current.PlayerRejoined += session.OnRejoin;
            _session = session;
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
    private static class Announce
    {
        private static void Postfix() => Publish();
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
    private static class Clear
    {
        private static void Prefix() => Stop();
    }
}
