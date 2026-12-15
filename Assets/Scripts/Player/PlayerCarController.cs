using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using Unity.Netcode.Components;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody), typeof(NetworkTransform))]
public class PlayerCarController : NetworkBehaviour
{
    [SerializeField] private float moveSpeed = 15f;
    [SerializeField] private float turnSpeed = 100f;
    [SerializeField] private float acceleration = 25f;
    private const double InputInterval = 1.0 / 30.0;
    private const double InputTimeout = 0.25;

    private Rigidbody rb;
    private GameManager gameManager;
    private Vector2 serverInput;
    private double lastInputTime, nextSendTime;
    public Vector3 PreImpactVelocity { get; private set; }

    private void Awake() => rb = GetComponent<Rigidbody>();

    public override void OnNetworkSpawn()
    {
        serverInput = Vector2.zero;
        lastInputTime = double.NegativeInfinity;
        nextSendTime = 0;
        PreImpactVelocity = Vector3.zero;
        // Fallback until the prefab is configured. Do not add network behaviours at runtime.
        if (!TryGetComponent<NetworkRigidbody>(out _))
        {
            rb.isKinematic = !IsServer;
            if (IsServer)
                Debug.LogWarning("CrashCrew: configure PlayerCar with NetworkRigidbody before final testing.", this);
        }
        if (IsOwner && IsClient)
            StartCoroutine(SetupCameraWhenReady());
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner || !IsClient) return;
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null || !gameManager.IsSpawned ||
            gameManager.CurrentState.Value != GameManager.MatchState.Playing) return;

        double now = Time.unscaledTimeAsDouble;
        if (now < nextSendTime) return;
        nextSendTime = now + InputInterval;

        Vector2 input = Vector2.zero;
        Keyboard keyboard = Keyboard.current;
        if (Application.isFocused && keyboard != null)
        {
            if (keyboard.wKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.aKey.isPressed) input.x -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
        }
        if (IsServer) AcceptServerInput(input);
        else gameManager.SubmitVehicleInputRpc(NetworkObjectId, input);
    }

    // Called only on the server, after GameManager validates the RPC sender.
    public void AcceptServerInput(Vector2 input)
    {
        if (!IsSpawned || !IsServer ||
            float.IsNaN(input.x) || float.IsInfinity(input.x) ||
            float.IsNaN(input.y) || float.IsInfinity(input.y)) return;
        serverInput = new Vector2(Mathf.Clamp(input.x, -1f, 1f),
                                  Mathf.Clamp(input.y, -1f, 1f));
        lastInputTime = Time.unscaledTimeAsDouble;
    }

    private void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || rb.isKinematic) return;
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null || !gameManager.IsSpawned ||
            gameManager.CurrentState.Value != GameManager.MatchState.Playing)
        {
            serverInput = Vector2.zero;
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
            PreImpactVelocity = Vector3.zero;
            return;
        }
        if (Time.unscaledTimeAsDouble - lastInputTime > InputTimeout)
            serverInput = Vector2.zero;
        Vector3 forward = rb.rotation * Vector3.forward;
        Vector3 target = forward * (serverInput.y * moveSpeed);
        Vector3 v = rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z),
            target, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);
        float turn = serverInput.x * turnSpeed * Time.fixedDeltaTime;
        rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, turn, 0f));
        PreImpactVelocity = rb.linearVelocity;
    }

    private IEnumerator SetupCameraWhenReady()
    {
        while (IsSpawned && IsOwner)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.TryGetComponent<PlayerCameraFollow>(out var follow))
            {
                follow.SetTarget(transform);
                yield break;
            }
            yield return null;
        }
    }

    public override void OnNetworkDespawn()
    {
        StopAllCoroutines();
        serverInput = Vector2.zero;
        PreImpactVelocity = Vector3.zero;
    }
}
