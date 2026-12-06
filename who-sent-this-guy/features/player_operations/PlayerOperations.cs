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
    private ulong lastResponse;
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
        var state = gel.ReadGelState();
        round = state.Stamp.RoundEpoch;
        Gun = state.Guns.Single(g => g.PlayerId == player);
        gel.GelStateChanged += StateChanged;
        gel.GelCommandResolved += Resolved;
    }
    public GripParticipant? Held(ulong cargoId) =>
        cargo.ReadParticipants(cargoId).FirstOrDefault(p => p.PlayerId == player);

    public void ToggleGun(ulong cargoId)
    {
        if (Held(cargoId) == null) Armed = !Armed;
        else Feedback = "Release cargo first";
    }
    public void GrabOrRelease(ulong cargoId, ulong? target, Vector3 localPoint)
    {
        var held = Held(cargoId);
        if (held != null) Release(held);
        else if (!Armed && target.HasValue) cargo.RequestGrab(nextKey(), cargoId, localPoint, target);
    }
    public void Release(GripParticipant grip) =>
        cargo.RequestRelease(nextKey(), grip.CargoId, grip.TargetEntityId);
    public void MoveGrip(GripParticipant grip, Vector3 position, Quaternion orientation) =>
        cargo.SubmitGripTarget(nextKey(), grip.CargoId, position, orientation, grip.TargetEntityId);

    public void Fire(Vector3 origin, Vector3 direction, ulong target, Vector3 point)
    {
        if (!Armed) return;
        Feedback = "Firing...";
        gel.RequestFireGel(new(nextKey(), Gun.GunId, origin, direction.Normalized(), target, point, Gun.GunRevision));
    }
    public void Recover(ulong target)
    {
        if (!Armed) return;
        Feedback = "Recovering...";
        gel.RequestRecoverGel(new(nextKey(), Gun.GunId, target, Gun.GunRevision));
    }
    private void StateChanged(GelStateSnapshot state)
    {
        if (state.Stamp.RoundEpoch != round) return;
        UpdateGun(state.Guns.FirstOrDefault(g => g.GunId == Gun.GunId));
    }
    private void UpdateGun(GelGunSnapshot? gun)
    {
        if (gun != null && gun.GunId == Gun.GunId && gun.GunRevision >= Gun.GunRevision) Gun = gun;
    }
    private void Resolved(GelCommandResult result)
    {
        var key = result.Resolution.Key;
        if (key.RoundEpoch != round || key.PlayerId != player) return;
        UpdateGun(result.Gun);
        if (key.RequestId <= lastResponse) return;
        lastResponse = key.RequestId;
        Feedback = result.Resolution.Code == ResultCode.Accepted ?
            (result.UnitsDelta < 0 ? "Fired" : "Recovered") : result.Resolution.Code.ToString();
    }
    public void Dispose()
    {
        gel.GelStateChanged -= StateChanged;
        gel.GelCommandResolved -= Resolved;
    }
}
