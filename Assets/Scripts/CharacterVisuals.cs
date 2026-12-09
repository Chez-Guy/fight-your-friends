using UnityEngine;

/// <summary>Procedural animation for the separate character art.</summary>
[RequireComponent(typeof(PlayerController))]
public class CharacterVisuals : MonoBehaviour
{
    [Header("Character parts")]
    [SerializeField] private Transform leftLeg;
    [SerializeField] private Transform rightLeg;
    [SerializeField] private Transform body;
    [SerializeField] private Transform face;

    [Header("Animation")]
    [SerializeField] private float walkCyclesPerSecond = 3f;
    [SerializeField] private float legSwingDegrees = 25f;
    [SerializeField] private float bodyBob = 0.035f;

    private PlayerController player;
    private Vector3 bodyStart, bodyScale, faceStart, faceScale;
    private Quaternion leftStartRotation, rightStartRotation;
    private bool faceSharesBodyParent;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        // Existing projects without assigned fields can still use the original names.
        if (leftLeg == null) leftLeg = transform.Find("Left Leg");
        if (rightLeg == null) rightLeg = transform.Find("Right Leg");
        if (body == null) body = transform.Find("Body");
        if (face == null) face = transform.Find("Face");

        if (leftLeg != null) leftStartRotation = leftLeg.localRotation;
        if (rightLeg != null) rightStartRotation = rightLeg.localRotation;
        if (body != null) { bodyStart = body.localPosition; bodyScale = body.localScale; }
        if (face != null)
        {
            faceStart = face.localPosition;
            faceScale = face.localScale;
            faceSharesBodyParent = body != null && face.parent == body.parent;
        }
        if (leftLeg == null || rightLeg == null || body == null)
            Debug.LogWarning("CharacterVisuals: assign the missing character parts in the Inspector.", this);
    }

    private void LateUpdate()
    {
        if (SurvivalGame.Instance != null && !SurvivalGame.Instance.IsPlaying) return;

        bool grounded = player.GroundedForAnimation;
        bool walking = grounded && Mathf.Abs(player.HorizontalInput) > 0.01f;
        float cycle = Time.time * walkCyclesPerSecond * 2f * Mathf.PI;
        float swing = walking ? Mathf.Sin(cycle) * legSwingDegrees : (grounded ? 0f : 12f);
        if (leftLeg != null)
            leftLeg.localRotation = leftStartRotation * Quaternion.Euler(0f, 0f, swing);
        if (rightLeg != null)
            rightLeg.localRotation = rightStartRotation * Quaternion.Euler(0f, 0f, -swing);

        float lift = walking ? Mathf.Abs(Mathf.Sin(cycle)) * bodyBob : 0f;
        Vector3 poseScale = grounded ? Vector3.one : new Vector3(0.96f, 1.04f, 1f);
        if (body != null)
        {
            body.localPosition = bodyStart + Vector3.up * lift;
            body.localScale = Vector3.Scale(bodyScale, poseScale);
        }
        // A separate Face sibling follows the body; if Face is parented to Body,
        // it already inherits the body's motion and must not be transformed twice.
        if (face != null && faceSharesBodyParent)
        {
            face.localPosition = bodyStart + Vector3.Scale(faceStart - bodyStart, poseScale) + Vector3.up * lift;
            face.localScale = Vector3.Scale(faceScale, poseScale);
        }
    }

    private void OnDisable()
    {
        if (leftLeg != null) leftLeg.localRotation = leftStartRotation;
        if (rightLeg != null) rightLeg.localRotation = rightStartRotation;
        if (body != null) { body.localPosition = bodyStart; body.localScale = bodyScale; }
        if (face != null && faceSharesBodyParent) { face.localPosition = faceStart; face.localScale = faceScale; }
    }
}
