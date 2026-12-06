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
    private Label mode = null!, grips = null!, inventory = null!, result = null!;
    private PlayerViewSettings viewSettings = null!;
    private Label hints = null!;
    private string controlsHint = "";
    private Vector2? lastPointer;
    private bool Looking => Input.MouseMode == Input.MouseModeEnum.ConfinedHidden;
    private readonly HashSet<Key> keys = new();
    private PlayerBody player = null!;
    private Node3D viewGun = null!, viewMuzzle = null!, handMuzzle = null!;
    private MeshInstance3D gelStrand = null!;
    private Node3D eye = null!;
    private CourierPose cageHandler = null!, henHandler = null!;
    private PlayerOperations tools = null!;
    private MockServices mock = null!;
    private uint epoch;
    private Scenario scenario;
    private ulong? hitId;
    private Vector3 hitLocal;
    private PhysicsRayQueryParameters3D aimRay = null!;
    private bool verify, verifyMovement, verifyDrag;
    private ulong? anchorGel;
    private Vector3 dragOffset;
    private float jumpBuffer;
    private bool releaseSent;
    private int frame;

    public override void _Ready()
    {
        player = GetNode<PlayerBody>("Player");
        aimRay = new() { Exclude = new() { player.GetRid() } };
        eye = player.GetNode<Node3D>("Eye");
        gelStrand = GetNode<MeshInstance3D>("GelStrand");
        viewGun = player.Camera.GetNode<Node3D>("Gun");
        var heldGun = (Node3D)viewGun.Duplicate();
        heldGun.Transform = Transform3D.Identity;
        player.Model.ToolSocket.AddChild(heldGun);
        viewMuzzle = viewGun.GetNode<Node3D>("Muzzle");
        handMuzzle = heldGun.GetNode<Node3D>("Muzzle");
        cageHandler = GetNode<CourierPose>("CageHandler/Courier");
        henHandler = GetNode<CourierPose>("HenHandler/Courier");
        BindTarget(Cage, GetNode<StaticBody3D>("Cage"));
        BindTarget(Chicken, GetNode<StaticBody3D>("Chicken"));
        var ui = new CanvasLayer();
        AddChild(ui);
        var hud = GD.Load<PackedScene>("res://tests/player_operations/DispatchHud.tscn").Instantiate<Control>();
        ui.AddChild(hud);
        hints = hud.GetNode<Label>("Keys/Hints");
        controlsHint = hints.Text;
        mode = hud.GetNode<Label>("Station/Mode");
        grips = hud.GetNode<Label>("Team/Grips");
        inventory = hud.GetNode<Label>("Tool/Inventory");
        result = hud.GetNode<Label>("Tool/Result");
        verify = OS.GetCmdlineUserArgs().Contains("--verify");
        verifyMovement = OS.GetCmdlineUserArgs().Contains("--verify-movement");
        verifyDrag = OS.GetCmdlineUserArgs().Contains("--verify-drag");
        verify |= verifyMovement || verifyDrag;
        viewSettings = hud.GetNode<PlayerViewSettings>("ViewSettings");
        viewSettings.Initialize(player, GetNode<DirectionalLight3D>("Sun"), () => SetMouseLook(true));
        if (!verify) SetMouseLook(GetWindow().HasFocus());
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
        anchorGel = null;
        gelStrand.Hide();
        scenario = next;
        ClearMovementInput();
        player.Position = new(0, 0.02f, 2.8f);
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
            old.GetParent().RemoveChild(old);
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
                var attachment = state.Connections.Single(c => c.IsActive && c.EntityAId == block.GelId);
                targets[attachment.EntityBId].AddChild(node);
                BindTarget(block.GelId, node);
            }
            node.GlobalPosition = block.Pose.PositionM;
        }
    }
    private Vector3 Direction => -player.Camera.GlobalBasis.Z;
    private void Aim()
    {
        var origin = player.Camera.GlobalPosition;
        aimRay.From = origin;
        const float reach = 5f;
        aimRay.To = origin + Direction * (reach + origin.DistanceTo(eye.GlobalPosition));
        using var hit = GetWorld3D().DirectSpaceState.IntersectRay(aimRay);
        hitId = null;
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is not Node3D node || !node.HasMeta("entity")) return;
        var point = hit["position"].AsVector3();
        if (point.DistanceSquaredTo(eye.GlobalPosition) > reach * reach) return;
        hitId = node.GetMeta("entity").AsUInt64();
        hitLocal = node.ToLocal(point);
    }
    // A gel patch is part of its host for grabs and shots, but remains individually recoverable.
    private ulong? AimedCargo(out Vector3 point)
    {
        point = hitLocal;
        if (hitId is Cage or Chicken) return hitId;
        if (hitId is not ulong id || !targets.TryGetValue(id, out var patch)
            || patch.GetParent() is not Node3D host || !host.HasMeta("entity")) return null;
        point = host.ToLocal(patch.ToGlobal(hitLocal));
        return host.GetMeta("entity").AsUInt64();
    }

    private void Act(Key key)
    {
        switch (key)
        {
            case Key.Key1: Reset(Scenario.Normal); break;
            case Key.Key2: Reset(Scenario.FullGun); break;
            case Key.Key3: Reset(Scenario.Contested); break;
            case Key.Key4: Reset(Scenario.HeavyCargo); break;
            case Key.Space: jumpBuffer = 0.1f; releaseSent = false; break;
            case Key.V:
                if (player.ReadActiveContext() == CameraContextKind.FirstPerson)
                    player.EnterContext("seat-preview", CameraContextKind.ThirdPerson, 0);
                else player.ExitContext("seat-preview");
                break;
            case Key.E:
                var grabTarget = AimedCargo(out var grabPoint);
                tools.GrabOrRelease(Cage, grabTarget, grabPoint);
                break;
            case Key.Q: tools.ToggleGun(Cage); break;
            case Key.F:
                if (AimedCargo(out var point) is ulong target)
                    tools.Fire(player.Camera.GlobalPosition, Direction, Cage, target, point);
                break;
            case Key.R when hitId > Chicken: tools.Recover(hitId.Value); break;
        }
    }
    private void SetMouseLook(bool active)
    {
        Input.MouseMode = active ? Input.MouseModeEnum.ConfinedHidden : Input.MouseModeEnum.Visible;
        lastPointer = null;
        viewSettings.Visible = !active;
        hints.Text = active ? controlsHint : "单击场景或按 Esc 返回游戏";
        if (!active) ClearMovementInput();
    }

    public override void _Input(InputEvent input)
    {
        if (verify || !Looking || input is not InputEventMouseMotion motion)
            return;

        // Streamed desktops can deliver absolute pointer coordinates as raw captured motion.
        // Use the difference between viewport positions for both physical and virtual mice.
        var viewport = GetViewport();
        var position = motion.Position;
        if (lastPointer is Vector2 previous)
            player.Look(viewport.GetScreenTransform().BasisXform(position - previous));
        lastPointer = position;
        var bounds = viewport.GetVisibleRect();
        if (!bounds.Grow(-2).HasPoint(position))
        {
            lastPointer = null;
            viewport.WarpMouse(bounds.GetCenter());
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (verify) return;
        if (input is InputEventKey { Echo: false } key)
        {
            if (key.Pressed && key.Keycode == Key.Escape)
            {
                SetMouseLook(!Looking);
                return;
            }
            if (key.Pressed && Looking) { if (keys.Add(key.Keycode)) Act(key.Keycode); }
            else keys.Remove(key.Keycode);
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (!Looking) SetMouseLook(true);
            else Act(Key.F);
        }
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusOut && !verify && IsNodeReady()) SetMouseLook(false);
    }
    private void ClearMovementInput()
    {
        keys.Clear();
        jumpBuffer = 0;
        releaseSent = false;
    }

    private float ConsumeJump(float delta, ref GripParticipant? grip)
    {
        if (jumpBuffer <= 0) return 0;
        jumpBuffer -= delta;
        if (!player.IsOnFloor()) return 0;
        if (grip != null)
        {
            // The lab assigns the loose hen its own light mass. The snapshot describes the cage.
            float? mass = grip.TargetEntityId == Chicken ? 2f : mock.ReadCargo(grip.CargoId)?.MassKg;
            if (mass == null) return 0;
            if (mass > 35f)
            {
                if (!releaseSent) tools.Release(grip);
                releaseSent = true;
                grip = tools.Held(grip.CargoId);
                if (grip != null) return 0;
            }
        }
        jumpBuffer = 0;
        return grip == null ? PlayerBody.JumpSpeed : PlayerBody.CarryJumpSpeed;
    }

    private int Down(Key k) => keys.Contains(k) ? 1 : 0;
    public override void _PhysicsProcess(double delta)
    {
        var localGrip = tools.Held(Cage);
        float jumpSpeed = ConsumeJump((float)delta, ref localGrip);
        var gelId = tools.DragGel(localGrip);
        if (gelId != anchorGel && gelId.HasValue && localGrip is { } grip)
            dragOffset = player.ToLocal(targets[grip.TargetEntityId].ToGlobal(grip.LocalPointM));
        anchorGel = gelId;
        var localPose = tools.Armed ? CourierPose.HandPose.Aim :
            localGrip != null ? CourierPose.HandPose.Carry : CourierPose.HandPose.Free;
        player.Move(new(Down(Key.D) - Down(Key.A), Down(Key.S) - Down(Key.W)), delta, localPose,
            keys.Contains(Key.Shift), jumpSpeed, gelId.HasValue);
        if (localGrip is { } held && (gelId.HasValue || !tools.Armed))
        {
            var destination = gelId.HasValue ? player.ToGlobal(dragOffset) : player.Camera.GlobalPosition + Direction * 1.6f;
            if (gelId.HasValue)
            {
                var current = targets[held.TargetEntityId].ToGlobal(held.LocalPointM);
                destination = current.Lerp(destination, 1f - Mathf.Exp(-8f * (float)delta));
            }
            tools.MoveGrip(held, destination, Quaternion.Identity);
        }
        Aim();
        float dt = (float)delta;
        viewGun.Visible = tools.Armed && player.ReadActiveContext() == CameraContextKind.FirstPerson;
        ShowGelStrand(gelId);
        var participants = mock.ReadParticipants(Cage);
        cageHandler.UpdatePose(0, dt, participants.Any(p => p.PlayerId == 2 && p.TargetEntityId == Cage)
            ? CourierPose.HandPose.Carry : CourierPose.HandPose.Free);
        henHandler.UpdatePose(0, dt, participants.Any(p => p.PlayerId == 3 && p.TargetEntityId == Chicken)
            ? CourierPose.HandPose.Carry : CourierPose.HandPose.Free);
        string Crew(ulong id) => string.Join(" + ", participants.Where(p => p.TargetEntityId == id).Select(p => "P" + p.PlayerId));
        grips.Text = $"笼体 101    {Crew(Cage)}\n离笼鸡 102    {Crew(Chicken)}";
        string view = player.ReadActiveContext() == CameraContextKind.FirstPerson ? "第一人称" : "第三人称";
        string fixture = scenario switch { Scenario.FullGun => "满枪", Scenario.Contested => "抢收", Scenario.HeavyCargo => "重货", _ => "普通" };
        mode.Text = $"{fixture}模拟   /   {view}";
        string heldLabel = gelId.HasValue ? "拖动中 · E 脱离" : localGrip != null ? "抓持" : tools.Armed ? "凝胶枪" : "空手";
        inventory.Text = $"{heldLabel}    ·    {tools.Gun.StoredUnits} / {tools.Gun.CapacityUnits}";
        string feedback = tools.Feedback switch
        {
            "Detached" => "已脱离", "Ready" => "就绪", "Fired" => "已发射", "Recovered" => "已回收",
            "Release cargo first" => "请先松手", _ => tools.Feedback
        };
        result.Text = $"{feedback}    ·    目标 {hitId?.ToString() ?? "—"}    ·    v{tools.Gun.GunRevision}";
        if (verifyDrag) VerifyDrag(++frame);
        else if (verifyMovement) VerifyMovement(++frame);
        else if (verify) Verify(++frame);
    }
    private void ShowGelStrand(ulong? gelId)
    {
        gelStrand.Visible = gelId.HasValue;
        if (gelId is not ulong id) return;
        var muzzle = viewGun.Visible ? viewMuzzle : handMuzzle;
        var start = muzzle.GlobalPosition;
        var span = targets[id].GlobalPosition - start;
        if (span.LengthSquared() < 0.000001f) { gelStrand.Hide(); return; }
        var basis = new Basis(new Quaternion(Vector3.Up, span.Normalized())).ScaledLocal(new(1, span.Length(), 1));
        gelStrand.GlobalTransform = new(basis, start + span * 0.5f);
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
                    Check(player.Position.Z < 2.3f, "walk");
                    Act(Key.V); Check(player.ReadActiveContext() == CameraContextKind.ThirdPerson, "third person"); break;
                case 50: Act(Key.V); Check(player.ReadActiveContext() == CameraContextKind.FirstPerson, "first person"); break;
                case 70:
                    Point(targets[Cage].Position + Vector3.Right * 0.38f);
                    Act(Key.E);
                    Check(tools.Held(Cage)?.TargetEntityId == Cage && mock.ReadParticipants(Cage).Count(p => p.TargetEntityId == Cage) == 2
                        && mock.ReadParticipants(Cage).Single(p => p.TargetEntityId == Chicken).PlayerId == 3, "101=P2,P1 102=P3"); break;
                case 82:
                    Act(Key.V);
                    var leftGlove = player.Model.GetNode<Node3D>("ShoulderLeft/HandLeft");
                    var rightGlove = player.Model.GetNode<Node3D>("ShoulderRight/HandRight");
                    Check(player.Model.ToLocal(leftGlove.GlobalPosition).Z < -0.12f
                        && player.Model.ToLocal(rightGlove.GlobalPosition).Z < -0.12f
                        && !player.Model.ToolSocket.IsVisibleInTree() && inventory.Text.StartsWith("抓持"), "confirmed two-hand carry pose");
                    break;
                case 113: Act(Key.V); break;
                case 120: Act(Key.E); Check(tools.Held(Cage) == null && mock.ReadParticipants(Cage).Length == 2, "release local only"); Act(Key.Q); break;
                case 135:
                    Point(targets[Cage].Position + Vector3.Right * 0.3f); Act(Key.F);
                    Check(tools.Feedback == "Fired" && tools.Gun.StoredUnits == 1 && targets.ContainsKey(702), "fire"); break;
                case 148:
                    Check(viewGun.IsVisibleInTree() && !player.Model.ToolSocket.IsVisibleInTree(), "first-person tool only");
                    Act(Key.V);
                    break;
                case 162:
                    Check(!viewGun.IsVisibleInTree() && player.Model.ToolSocket.GetChild<Node3D>(0).IsVisibleInTree(),
                        "third-person equipped tool on glove");
                    break;
                case 184: Act(Key.V); break;
                case 195:
                    Point(targets[702].GlobalPosition); Act(Key.R);
                    Check(tools.Feedback == "Recovered" && tools.Gun.StoredUnits == 2 && !targets.ContainsKey(702), "recover"); break;
                case 255: Act(Key.Key2); Act(Key.Q); break;
                case 265:
                    Point(targets[701].GlobalPosition); Act(Key.R);
                    Check(tools.Feedback == "GelGunFull" && tools.Gun.StoredUnits == 3 && targets.ContainsKey(701), "full"); break;
                case 325: Act(Key.Key3); Act(Key.Q); break;
                case 335:
                    Point(targets[701].GlobalPosition); Act(Key.R);
                    Check(tools.Feedback == "GelAlreadyRecovered" && tools.Gun.StoredUnits == 2 && !targets.ContainsKey(701), "contested"); break;
                case 372: Act(Key.Key1); break;
                case 375:
                    Check(!viewGun.IsVisibleInTree() && !player.Model.ToolSocket.Visible
                        && player.Model.GetNode<Node3D>("ShoulderRight").Rotation.IsZeroApprox(), "reset clears tool and pose");
                    break;
                case 395: GD.Print("P1 PASS"); GetTree().Quit(); break;
            }
        }
        catch (Exception e) { GD.PushError("P1 FAIL " + e.Message); GetTree().Quit(1); }
    }
    public override void _ExitTree()
    {
        aimRay?.Dispose();
        tools?.Dispose();
        if (mock != null) mock.GelStateChanged -= RenderBlocks;
        if (!verify) Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}
