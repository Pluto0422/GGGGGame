using System;
using System.Linq;
using DeliveryGame.Contracts;
using Godot;

namespace DeliveryGame.PlayerOperations;

public sealed class PlayerOperations : IDisposable
{
    private readonly IGelService gel;
    private readonly IPhysicsObjectService cargo;
    private readonly Func<CommandKey> nextKey;
    private readonly ulong player;
    private readonly uint round;
    private sealed record Shot(CommandKey Key, ulong CargoId, ulong Target, Vector3 Point);
    private sealed record Tether(ulong GelId, ulong CargoId, ulong Target, uint Revision);
    private GelStateSnapshot latestState;
    private Shot? pendingShot;
    private Tether? tether;
    private CommandKey? latestIntent;
    private bool latestIntentFires;

    public ulong? DragGel(GripParticipant? grip) =>
        tether is { } t && grip?.CargoId == t.CargoId && grip.TargetEntityId == t.Target ? t.GelId : null;

    public GelGunSnapshot Gun { get; private set; }
    public bool Armed { get; private set; }
    public string Feedback { get; private set; } = "Ready";

    public PlayerOperations(IPhysicsObjectService cargo, IGelService gel,
        Func<CommandKey> nextKey, ulong player)
    {
        this.cargo = cargo;
        this.gel = gel;
        this.nextKey = nextKey;
        this.player = player;
        latestState = gel.ReadGelState();
        round = latestState.Stamp.RoundEpoch;
        Gun = latestState.Guns.Single(g => g.PlayerId == player);
        gel.GelStateChanged += StateChanged;
        gel.GelCommandResolved += Resolved;
    }
    public GripParticipant? Held(ulong cargoId) =>
        cargo.ReadParticipants(cargoId).FirstOrDefault(p => p.PlayerId == player);

    public void ToggleGun(ulong cargoId)
    {
        if (Held(cargoId) == null)
        {
            pendingShot = null;
            EndTether(dissolve: true);
            Armed = !Armed;
        }
        else Feedback = "Release cargo first";
    }
    public void GrabOrRelease(ulong cargoId, ulong? target, Vector3 localPoint)
    {
        pendingShot = null;
        var held = Held(cargoId);
        if (held != null) Release(held);
        else if (tether != null) EndTether(dissolve: true);
        else if (!Armed && target.HasValue) cargo.RequestGrab(nextKey(), cargoId, localPoint, target);
    }
    public void Release(GripParticipant grip)
    {
        pendingShot = null;
        if (DragGel(grip).HasValue)
        {
            EndTether(dissolve: true);
            Feedback = "Detached";
        }
        else cargo.RequestRelease(nextKey(), grip.CargoId, grip.TargetEntityId);
    }
    private void EndTether(bool dissolve)
    {
        if (tether is not { } t) return;
        tether = null;
        cargo.RequestRelease(nextKey(), t.CargoId, t.Target);
        if (dissolve)
            gel.RequestRecoverGel(new(nextKey(), Gun.GunId, t.GelId, Gun.GunRevision));
    }
    public void MoveGrip(GripParticipant grip, Vector3 position, Quaternion orientation) =>
        cargo.SubmitGripTarget(nextKey(), grip.CargoId, position, orientation, grip.TargetEntityId);

    public void Fire(Vector3 origin, Vector3 direction, ulong cargoId, ulong target, Vector3 point)
    {
        if (!Armed) return;
        Feedback = "Firing...";
        var key = nextKey();
        pendingShot = new(key, cargoId, target, point);
        latestIntent = key;
        latestIntentFires = true;
        gel.RequestFireGel(new(key, Gun.GunId, origin, direction.Normalized(), target, point, Gun.GunRevision));
    }
    public void Recover(ulong target)
    {
        if (!Armed) return;
        Feedback = "Recovering...";
        var key = nextKey();
        latestIntent = key;
        latestIntentFires = false;
        gel.RequestRecoverGel(new(key, Gun.GunId, target, Gun.GunRevision));
    }
    private void StateChanged(GelStateSnapshot state)
    {
        if (state.Stamp.RoundEpoch != round || state.Stamp.Revision < latestState.Stamp.Revision) return;
        latestState = state;
        UpdateGun(state.Guns.FirstOrDefault(g => g.GunId == Gun.GunId));
        if (tether is { } t && GelRemoved(t.GelId, t.Revision))
            EndTether(dissolve: false);
    }
    private bool GelRemoved(ulong id, uint revision) =>
        latestState.Stamp.Revision >= revision && latestState.Blocks.All(b => b.GelId != id);

    private void UpdateGun(GelGunSnapshot? gun)
    {
        if (gun != null && gun.GunId == Gun.GunId && gun.GunRevision >= Gun.GunRevision) Gun = gun;
    }
    private void Resolved(GelCommandResult result)
    {
        var key = result.Resolution.Key;
        if (key.RoundEpoch != round || key.PlayerId != player) return;
        if (result.Gun is { } gun && gun.GunId != Gun.GunId) return;
        UpdateGun(result.Gun);
        if (pendingShot is { } shot && shot.Key == key)
        {
            pendingShot = null;
            if (Armed && result.Resolution.Code == ResultCode.Accepted
                && result.GelId is ulong id && !GelRemoved(id, result.Resolution.Stamp.Revision)
                && (Held(shot.CargoId) == null || tether != null))
            {
                EndTether(dissolve: true);
                tether = new(id, shot.CargoId, shot.Target, result.Resolution.Stamp.Revision);
                cargo.RequestGrab(nextKey(), shot.CargoId, shot.Point, shot.Target);
            }
        }
        if (key != latestIntent) return;
        latestIntent = null;
        Feedback = result.Resolution.Code == ResultCode.Accepted ?
            (latestIntentFires ? "Fired" : "Recovered") : result.Resolution.Code.ToString();
    }
    public void Dispose()
    {
        gel.GelStateChanged -= StateChanged;
        gel.GelCommandResolved -= Resolved;
    }
}
