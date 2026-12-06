using DeliveryGame.Contracts;
using Godot;

namespace DeliveryGame.PlayerOperations;

public partial class PlayerBody : CharacterBody3D, ICameraContextService
{
    public Camera3D Camera => GetNode<Camera3D>("Eye/Camera");
    private Node3D Eye => GetNode<Node3D>("Eye");
    private Node3D Model => GetNode<Node3D>("Model");
    private string? context;
    private float stride;
    private float swing;
    private Node3D[] arms = null!, legs = null!;
    public override void _Ready()
    {
        arms = new[] { Model.GetNode<Node3D>("ArmLeft"), Model.GetNode<Node3D>("ArmRight") };
        legs = new[] { Model.GetNode<Node3D>("LegLeft"), Model.GetNode<Node3D>("LegRight") };
        foreach (var side in new[] { "Left", "Right" })
        {
            Model.GetNode<Node3D>("Hand" + side).Reparent(Model.GetNode<Node3D>("Arm" + side));
            Model.GetNode<Node3D>("Foot" + side).Reparent(Model.GetNode<Node3D>("Leg" + side));
        }
    }
    public void Look(Vector2 mouse)
    {
        RotateY(-mouse.X * 0.0025f);
        Eye.Rotation = new(Mathf.Clamp(Eye.Rotation.X - mouse.Y * 0.0025f, -1.35f, 1.35f), 0, 0);
    }
    public void Move(Vector2 axis, double dt)
    {
        var v = Basis * new Vector3(axis.X, 0, axis.Y).LimitLength() * 3f;
        Velocity = new(v.X, IsOnFloor() ? 0 : Velocity.Y - 12f * (float)dt, v.Z);
        MoveAndSlide();
        var speed = new Vector2(GetRealVelocity().X, GetRealVelocity().Z).Length();
        stride += speed * (float)dt * 4.8f;
        swing = Mathf.MoveToward(swing, Mathf.Min(speed / 3, 1), 6 * (float)dt);
        float step = Mathf.Sin(stride) * swing;
        for (int i = 0; i < 2; i++)
        {
            float angle = i == 0 ? step : -step;
            arms[i].Rotation = new(angle * 0.38f, 0, 0);
            legs[i].Rotation = new(-angle * 0.46f, 0, 0);
        }
        Model.Position = Vector3.Up * (Mathf.Abs(step) * 0.015f);
    }
    public void ResetView()
    {
        context = null;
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
