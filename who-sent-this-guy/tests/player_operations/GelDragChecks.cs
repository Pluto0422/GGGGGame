using System;
using System.Linq;
using Godot;
using DeliveryGame.Contracts;

namespace DeliveryGame.PlayerOperations.Tests;

public partial class PlayerLab
{
    private Vector3 cageStart, chickenStart, playerStart, gelStart, releasedAt;

    private void CheckPersonD()
    {
        var greybox = GD.Load<PackedScene>("res://greybox/scale_validation.tscn").Instantiate();
        try
        {
            var person = greybox.GetNode<Node3D>("PersonD");
            var reference = person.GetNode<CollisionShape3D>("Collision");
            var collider = player.GetNode<CollisionShape3D>("Collider");
            var original = (CapsuleShape3D)reference.Shape;
            var current = (CapsuleShape3D)collider.Shape;
            Check(Mathf.IsEqualApprox(current.Height, original.Height) && Mathf.IsEqualApprox(current.Radius, original.Radius)
                && collider.Position.IsEqualApprox(reference.Position)
                && player.GetNode<Node3D>("Eye").Position.IsEqualApprox(person.GetNode<Node3D>("EyePoint").Position),
                $"PersonD standing capsule {current.Height:F2} x {2 * current.Radius:F2} m and eye {player.GetNode<Node3D>("Eye").Position.Y:F2} m");
        }
        finally { greybox.Free(); }
    }

    private void VerifyDrag(int tick)
    {
        try
        {
            switch (tick)
            {
                case 8:
                    CheckPersonD();
                    cageStart = targets[Cage].GlobalPosition;
                    chickenStart = targets[Chicken].GlobalPosition;
                    playerStart = player.GlobalPosition;
                    Act(Key.Q);
                    Point(player.Camera.GlobalPosition + Vector3.Up + Vector3.Back);
                    Act(Key.F);
                    Check(tools.Gun.StoredUnits == 2 && tools.Held(Cage) == null, "miss leaves stock and grips unchanged");
                    player.ResetView();
                    Aim();
                    Check(hitId == 701, "spawn crosshair hits the existing cage patch");
                    Act(Key.F);
                    Check(tools.DragGel(tools.Held(Cage)) == 702 && tools.Held(Cage)?.TargetEntityId == Cage,
                        "confirmed shot attaches to actual cage hit");
                    gelStart = targets[702].GlobalPosition;
                    break;
                case 12:
                    Check(targets[Cage].GlobalPosition.DistanceTo(cageStart) < 0.001f, "attach preserves initial distance");
                    keys.Add(Key.A);
                    keys.Add(Key.Shift);
                    break;
                case 32:
                    Act(Key.V);
                    break;
                case 50:
                    var travel = player.GlobalPosition - playerStart;
                    var cageTravel = targets[Cage].GlobalPosition - cageStart;
                    var lag = (travel - cageTravel).Length();
                    Check(travel.Length() > 1 && Mathf.IsEqualApprox(player.Velocity.Length(), 3)
                        && cageTravel.Dot(travel.Normalized()) > 0.9f && lag is > 0.2f and < 0.45f && gelStrand.Visible,
                        "cage follows player at carrying speed across camera switch");
                    Check((targets[702].GlobalPosition - gelStart).DistanceTo(cageTravel) < 0.002f
                        && mock.ReadGelState().Blocks.Single(b => b.GelId == 702).Pose.PositionM.DistanceTo(targets[702].GlobalPosition) < 0.001f
                        && targets[Chicken].GlobalPosition.IsEqualApprox(chickenStart),
                        "attached gel follows cage and loose chicken stays put");
                    Point(player.Camera.GlobalPosition + Vector3.Up + Vector3.Back);
                    Check(hitId == null, "release aimed at empty space");
                    Act(Key.E);
                    releasedAt = targets[Cage].GlobalPosition;
                    playerStart = player.GlobalPosition;
                    Check(tools.Held(Cage) == null && tools.Armed && mock.ReadParticipants(Cage).Length == 2
                        && !targets.ContainsKey(702) && targets.ContainsKey(701) && tools.Feedback == "Detached",
                        "E detaches the local player, dissolves their gel and preserves the original patch");
                    break;
                case 72:
                    Check(!gelStrand.Visible && player.GlobalPosition.DistanceTo(playerStart) > 0.5f && targets[Cage].GlobalPosition.IsEqualApprox(releasedAt),
                        "released object stays at drop position while player walks away");
                    Reset(Scenario.Normal);
                    break;
                case 80:
                    Act(Key.Q);
                    Point(targets[Chicken].GlobalPosition);
                    Act(Key.F);
                    Check(tools.Held(Cage)?.TargetEntityId == Chicken, "shot selects loose chicken separately from cage");
                    keys.Add(Key.D);
                    break;
                case 97:
                    Check(targets[Chicken].GlobalPosition.DistanceTo(chickenStart) > 0.2f
                        && targets[Cage].GlobalPosition.IsEqualApprox(cageStart), "only the struck chicken follows");
                    Point(targets[702].GlobalPosition);
                    Act(Key.R);
                    Check(tools.Held(Cage) == null && !targets.ContainsKey(702) && tools.Gun.StoredUnits == 2,
                        "recovering the active gel detaches the chicken");
                    Reset(Scenario.Normal);
                    break;
                case 105:
                    mock.RequestGrab(new(epoch, 4, 1, 0), Cage, Vector3.Zero, Cage);
                    Act(Key.Q);
                    Point(targets[Cage].GlobalPosition + Vector3.Right * 0.4f);
                    Act(Key.F);
                    keys.Add(Key.A);
                    break;
                case 125:
                    Check(targets.ContainsKey(702) && tools.Held(Cage) == null
                        && targets[Cage].GlobalPosition.IsEqualApprox(cageStart) && mock.ReadParticipants(Cage).Length == 3,
                        "full target keeps other grips and cannot be towed");
                    Reset(Scenario.Normal);
                    break;
                case 132:
                    Act(Key.Q);
                    Point(targets[Chicken].GlobalPosition);
                    // A newer snapshot can arrive before the original fire acknowledgement.
                    void RecoverBeforeAcknowledgement(GelStateSnapshot state)
                    {
                        mock.GelStateChanged -= RecoverBeforeAcknowledgement;
                        tools.Recover(state.Blocks.Single(b => b.FiredByGunId == tools.Gun.GunId).GelId);
                    }
                    mock.GelStateChanged += RecoverBeforeAcknowledgement;
                    Act(Key.F);
                    Check(tools.Held(Cage) == null && !targets.ContainsKey(702) && tools.Gun.StoredUnits == 2,
                        "late fire confirmation cannot reattach recovered gel");
                    Reset(Scenario.Normal);
                    break;
                case 140:
                    Act(Key.Q);
                    Point(targets[Chicken].GlobalPosition);
                    for (int i = 0; i < 12; i++)
                    {
                        Act(Key.F);
                        var held = tools.Held(Cage);
                        Check(held?.TargetEntityId == Chicken && tools.DragGel(held) == (ulong)(702 + i)
                            && tools.Feedback == "Fired" && mock.ReadGelState().Blocks.Count == 2,
                            $"unlimited shot {i + 1} leaves just the active gel and original patch");
                        if (i % 2 == 1) Act(Key.E);
                    }
                    var remaining = mock.ReadGelState();
                    Check(tools.Armed && tools.Held(Cage) == null && remaining.Blocks.Single().GelId == 701
                        && remaining.Connections.Count == 1 && targets.Count == 3 && inventory.Text.Contains("∞"),
                        "unlimited HUD and no leftover gel, mesh or attachment after repeated detach");
                    GD.Print("GEL DRAG PASS");
                    GetTree().Quit();
                    break;
            }
        }
        catch (Exception e) { GD.PushError("GEL DRAG FAIL " + e.Message); GetTree().Quit(1); }
    }
}
