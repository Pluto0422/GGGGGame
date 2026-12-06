using Godot;

namespace DeliveryGame.PlayerOperations;

public partial class CourierPose : Node3D
{
    public enum HandPose { Free, Carry, Aim }

    private Node3D leftArm = null!, rightArm = null!, leftLeg = null!, rightLeg = null!;
    public Node3D ToolSocket { get; private set; } = null!;
    private float stride, swing, carry, aim;

    public override void _Ready()
    {
        leftArm = GetNode<Node3D>("ShoulderLeft");
        rightArm = GetNode<Node3D>("ShoulderRight");
        leftLeg = GetNode<Node3D>("LegLeft");
        rightLeg = GetNode<Node3D>("LegRight");
        ToolSocket = GetNode<Node3D>("ShoulderRight/HandRight/ToolSocket");
    }

    public void ResetPose()
    {
        stride = swing = carry = aim = 0;
        UpdatePose(0, 0, HandPose.Free);
    }

    public void UpdatePose(float speed, float delta, HandPose hands)
    {
        stride = Mathf.PosMod(stride + speed * delta * 4.8f, Mathf.Tau);
        swing = Mathf.MoveToward(swing, Mathf.Clamp(speed / 3f, 0, 1), 6f * delta);
        carry = Mathf.MoveToward(carry, hands == HandPose.Carry ? 1 : 0, 8f * delta);
        aim = Mathf.MoveToward(aim, hands == HandPose.Aim ? 1 : 0, 8f * delta);
        float step = Mathf.Sin(stride) * swing;
        float armSwing = step * 0.44f * (1f - carry - aim);

        // Both gloves reach forward for cargo. The tool leads on the right.
        leftArm.Rotation = new(armSwing + 1.13f * carry + 0.64f * aim, -0.34f * carry - 0.65f * aim, 0);
        rightArm.Rotation = new(-armSwing + 1.13f * carry + 1.16f * aim, 0.34f * carry, 0);
        leftLeg.Rotation = new(-step * 0.46f, 0, 0);
        rightLeg.Rotation = new(step * 0.46f, 0, 0);
        Position = Vector3.Up * (Mathf.Abs(step) * 0.015f);
        ToolSocket.Visible = hands == HandPose.Aim;
    }
}
