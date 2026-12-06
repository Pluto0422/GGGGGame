extends SceneTree

const LAB := preload("res://tests/player_operations/player_operations_test.tscn")

func _initialize() -> void:
    call_deferred("run")

func frames(count: int) -> void:
    for i in count:
        await physics_frame

func key(code: Key, pressed: bool) -> void:
    var event := InputEventKey.new()
    event.keycode = code
    event.pressed = pressed
    root.push_input(event, true)

func tap(code: Key) -> void:
    key(code, true)
    key(code, false)

func click() -> void:
    var event := InputEventMouseButton.new()
    event.button_index = MOUSE_BUTTON_LEFT
    event.position = root.get_visible_rect().get_center()
    event.pressed = true
    root.push_input(event, true)
    event.pressed = false
    root.push_input(event, true)

func run() -> void:
    var lab := LAB.instantiate()
    root.add_child(lab)
    await frames(20)
    if Input.mouse_mode == Input.MOUSE_MODE_VISIBLE:
        click()
    var cage: Node3D = lab.get_node("Cage")
    var player: Node3D = lab.get_node("Player")
    var start := cage.global_position
    tap(KEY_Q)
    await frames(20)
    click()
    await frames(30)
    tap(KEY_V)
    await frames(30)
    key(KEY_A, true)
    await frames(65)
    key(KEY_A, false)
    await frames(32)
    var dragged := cage.global_position.distance_to(start)
    if dragged < 1.5:
        push_error("Default crosshair, left click and side-step moved cage only %.2f m" % dragged)
        quit(1)
        return
    key(KEY_D, true)
    await frames(40)
    key(KEY_D, false)
    await frames(25)
    tap(KEY_E)
    var dropped := cage.global_position
    var player_at_release := player.global_position
    key(KEY_D, true)
    await frames(42)
    key(KEY_D, false)
    await frames(22)
    var walked := player.global_position.distance_to(player_at_release)
    if cage.global_position.distance_to(dropped) > 0.01 or walked < 1:
        push_error("Released cage must stay still while the player walks away")
        quit(1)
        return
    print("VISIBLE FOLLOW PASS: cage travelled %.2f m, player walked %.2f m after E, cage drift %.3f m" %
        [dragged, walked, cage.global_position.distance_to(dropped)])
    quit()
