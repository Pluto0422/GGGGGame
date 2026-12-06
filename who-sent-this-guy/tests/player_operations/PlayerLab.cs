using System;
using System.Collections.Generic;
using System.Linq;
using DeliveryGame.Contracts;
using Godot;

namespace DeliveryGame.PlayerOperations.Tests;

public partial class PlayerLab : Node3D
{
    private const ulong Cage = MockServices.Cage, Chicken = MockServices.Chicken;
    private readonly Dictionary<ulong, StaticBody3D> targets = new();
    private readonly Label hud = new();
    private readonly HashSet<Key> keys = new();
    private PlayerBody player = null!;
    private PlayerOperations tools = null!;
    private MockServices mock = null!;
    private uint epoch;
    private Scenario scenario;
    private ulong? hitId;
    private Vector3 hitLocal;
    private bool verify;
    private int frame;

    public override void _Ready()
    {
        player = GetNode<PlayerBody>("Player");
        BindTarget(Cage, GetNode<StaticBody3D>("Cage"));
        BindTarget(Chicken, GetNode<StaticBody3D>("Chicken"));
        var ui = new CanvasLayer();
        AddChild(ui);
        var panel = new PanelContainer { Position = new(24, 22) };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new(0.04f, 0.08f, 0.10f, 0.9f),
            BorderColor = Colors.Turquoise, BorderWidthLeft = 4, ContentMarginLeft = 15, ContentMarginRight = 15,
            ContentMarginTop = 10, ContentMarginBottom = 10 });
        ui.AddChild(panel);
        panel.AddChild(hud);
        hud.AddThemeFontSizeOverride("font_size", 20);
        var sight = new Label { Text = "+", HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(sight);
        sight.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        verify = OS.GetCmdlineUserArgs().Contains("--verify");
        Input.MouseMode = Input.MouseModeEnum.Captured;
        Reset(Scenario.Normal);
    }
    private void BindTarget(ulong id, StaticBody3D node)
    {
        targets.Add(id, node);
        node.SetMeta("entity", (long)id);
    }
    private void Reset(Scenario next)
    {
        if (epoch > 0) { mock.GelStateChanged -= RenderBlocks; tools.Dispose(); }
        scenario = next;
        keys.Clear();
        player.Position = new(0, 0.02f, 2);
        player.Velocity = Vector3.Zero;
        player.ResetView();
        targets[Cage].Position = new(0, 0.48f, -0.6f);
        targets[Chicken].Position = new(1.05f, 0.28f, 0);
        mock = new(++epoch, next, id => targets[id]);
        tools = new(mock, mock, mock.NextKey, MockServices.Player);
        mock.GelStateChanged += RenderBlocks;
        RenderBlocks(mock.ReadGelState());
        GD.Print($"Start {next}, round {epoch}");
    }
    private void RenderBlocks(GelStateSnapshot state)
    {
        foreach (var id in targets.Keys.Where(id => id != Cage && id != Chicken && state.Blocks.All(b => b.GelId != id)).ToArray())
        {
            var old = targets[id];
            RemoveChild(old);
            old.QueueFree();
            targets.Remove(id);
        }
        foreach (var block in state.Blocks)
        {
            if (!targets.TryGetValue(block.GelId, out var node))
            {
                node = new StaticBody3D();
                var size = Vector3.One * 0.24f;
                node.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
                node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size },
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = block.Color } });
                AddChild(node);
                BindTarget(block.GelId, node);
            }
            node.Position = block.Pose.PositionM;
        }
    }
    private Vector3 Direction => -player.Camera.GlobalBasis.Z;
    private void Aim()
    {
        var origin = player.Camera.GlobalPosition;
        var ray = PhysicsRayQueryParameters3D.Create(origin, origin + Direction * 5);
        ray.Exclude = new() { player.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        hitId = null;
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is not Node3D node || !node.HasMeta("entity")) return;
        hitId = node.GetMeta("entity").AsUInt64();
        hitLocal = node.ToLocal(hit["position"].AsVector3());
    }
    private void Act(Key key)
    {
        switch (key)
        {
            case Key.Key1: Reset(Scenario.Normal); break;
            case Key.Key2: Reset(Scenario.FullGun); break;
            case Key.Key3: Reset(Scenario.Contested); break;
            case Key.V:
                if (player.ReadActiveContext() == CameraContextKind.FirstPerson)
                    player.EnterContext("seat-preview", CameraContextKind.ThirdPerson, 0);
                else player.ExitContext("seat-preview");
                break;
            case Key.E: tools.GrabOrRelease(Cage, hitId is Cage or Chicken ? hitId : null, hitLocal); break;
            case Key.Q: tools.ToggleGun(Cage); break;
            case Key.F when hitId is Cage or Chicken: tools.Fire(player.Camera.GlobalPosition, Direction, hitId.Value, hitLocal); break;
            case Key.R when hitId > Chicken: tools.Recover(hitId.Value); break;
        }
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Echo: false } key)
        {
            if (key.Pressed && key.Keycode == Key.Escape)
            {
                keys.Clear();
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }
            if (key.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured) { keys.Add(key.Keycode); Act(key.Keycode); }
            else keys.Remove(key.Keycode);
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (Input.MouseMode == Input.MouseModeEnum.Visible) Input.MouseMode = Input.MouseModeEnum.Captured;
            else Act(Key.F);
        }
        if (input is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured && !verify)
            player.Look(motion.Relative);
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusOut) keys.Clear();
    }
    private int Down(Key k) => keys.Contains(k) ? 1 : 0;
    public override void _PhysicsProcess(double delta)
    {
        player.Move(new(Down(Key.D) - Down(Key.A), Down(Key.S) - Down(Key.W)), delta);
        if (tools.Held(Cage) is { } held)
            tools.MoveGrip(held, player.Camera.GlobalPosition + Direction * 1.6f, Quaternion.Identity);
        Aim();
        player.Camera.GetNode<MeshInstance3D>("Gun").Visible = tools.Armed;
        var grouped = mock.ReadParticipants(Cage).GroupBy(p => p.TargetEntityId)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(p => "P" + p.PlayerId))}");
        hud.Text = $"PLAYER OPERATIONS    /    {scenario} mock\n{player.ReadActiveContext()}    {(tools.Armed ? "Gel gun" : "Hands")}    Target {hitId?.ToString() ?? "—"}\n" +
            $"Gel  {tools.Gun.StoredUnits}/{tools.Gun.CapacityUnits}     rev {tools.Gun.GunRevision}     {tools.Feedback}\nGrips    {string.Join("    |    ", grouped)}\n\n" +
            "WASD move   ·   Mouse aim   ·   V camera\nE grab / release   ·   Q equip   ·   F fire   ·   R recover\n1 reset   ·   2 full gun   ·   3 contested gel";
        if (verify) Verify(++frame);
    }
    private void Point(Vector3 target) { player.Camera.LookAt(target); Aim(); }
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        GD.Print("PASS " + name);
    }
    private void Verify(int tick)
    {
        try
        {
            switch (tick)
            {
                case 10: keys.Add(Key.W); break;
                case 25:
                    keys.Remove(Key.W);
                    Check(player.Position.Z < 1.5f, "walk");
                    Act(Key.V); Check(player.ReadActiveContext() == CameraContextKind.ThirdPerson, "third person"); break;
                case 50: Act(Key.V); Check(player.ReadActiveContext() == CameraContextKind.FirstPerson, "first person"); break;
                case 70:
                    Point(targets[Cage].Position + Vector3.Right * 0.38f);
                    Act(Key.E);
                    Check(tools.Held(Cage)?.TargetEntityId == Cage && mock.ReadParticipants(Cage).Count(p => p.TargetEntityId == Cage) == 2
                        && mock.ReadParticipants(Cage).Single(p => p.TargetEntityId == Chicken).PlayerId == 3, "101=P2,P1 102=P3"); break;
                case 120: Act(Key.E); Check(tools.Held(Cage) == null && mock.ReadParticipants(Cage).Length == 2, "release local only"); Act(Key.Q); break;
                case 135:
                    Point(targets[Cage].Position + Vector3.Right * 0.3f); Act(Key.F);
                    Check(tools.Feedback == "Fired" && tools.Gun.StoredUnits == 1 && targets.ContainsKey(702), "fire"); break;
                case 195:
                    Point(targets[702].Position); Act(Key.R);
                    Check(tools.Feedback == "Recovered" && tools.Gun.StoredUnits == 2 && !targets.ContainsKey(702), "recover"); break;
                case 255: Act(Key.Key2); Act(Key.Q); break;
                case 265:
                    Point(targets[701].Position); Act(Key.R);
                    Check(tools.Feedback == "GelGunFull" && tools.Gun.StoredUnits == 3 && targets.ContainsKey(701), "full"); break;
                case 325: Act(Key.Key3); Act(Key.Q); break;
                case 335:
                    Point(targets[701].Position); Act(Key.R);
                    Check(tools.Feedback == "GelAlreadyRecovered" && tools.Gun.StoredUnits == 2 && !targets.ContainsKey(701), "contested"); break;
                case 395: GD.Print("P1 PASS"); GetTree().Quit(); break;
            }
        }
        catch (Exception e) { GD.PushError("P1 FAIL " + e.Message); GetTree().Quit(1); }
    }
    public override void _ExitTree()
    {
        tools?.Dispose();
        if (mock != null) mock.GelStateChanged -= RenderBlocks;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}
