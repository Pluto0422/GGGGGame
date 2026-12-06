using DeliveryGame.Contracts;
using Godot;

namespace DeliveryGame.PlayerOperations;

public partial class PlayerBody : CharacterBody3D, ICameraContextService
{
    public Camera3D Camera => GetNode<Camera3D>("Eye/Camera");
    private Node3D Eye => GetNode<Node3D>("Eye");
    public CourierPose Model { get; private set; } = null!;
    private string? context;

    public override void _Ready()
    {
        Model = GetNode<CourierPose>("Model");
    }
    public void Look(Vector2 mouse)
    {
        RotateY(-mouse.X * 0.0025f);
        Eye.Rotation = new(Mathf.Clamp(Eye.Rotation.X - mouse.Y * 0.0025f, -1.35f, 1.35f), 0, 0);
    }
    public void Move(Vector2 axis, double dt, CourierPose.HandPose hands = CourierPose.HandPose.Free)
    {
        var v = Basis * new Vector3(axis.X, 0, axis.Y).LimitLength() * 3f;
        Velocity = new(v.X, IsOnFloor() ? 0 : Velocity.Y - 12f * (float)dt, v.Z);
        MoveAndSlide();
        var real = GetRealVelocity();
        Model.UpdatePose(new Vector2(real.X, real.Z).Length(), (float)dt, hands);
    }
    public void ResetView()
    {
        context = null;
        Model.ResetPose();
        Model.Hide();
        Camera.Position = Vector3.Zero;
        Camera.Rotation = Vector3.Zero;
        Rotation = Vector3.Zero;
        Eye.Rotation = new(-0.18f, 0, 0);
    }
    public void EnterContext(string contextId, CameraContextKind kind, ulong focusId)
    {
        context = contextId;
        Model.Visible = kind == CameraContextKind.ThirdPerson;
        Camera.Position = Model.Visible ? new(0, 0.65f, 2.35f) : Vector3.Zero;
    }
    public void ExitContext(string contextId)
    {
        if (context != contextId) return;
        context = null;
        Model.Hide();
        Camera.Position = Vector3.Zero;
    }
    public CameraContextKind ReadActiveContext() => Model.Visible ? CameraContextKind.ThirdPerson : CameraContextKind.FirstPerson;
}
