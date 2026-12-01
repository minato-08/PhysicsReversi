using UnityEngine;
using System.Collections.Generic;
using System.Collections;

namespace PhysicsReversi.Walk
{
    public enum StoneStatus { Reserve, Held, OnBoard, Removed }

    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarryStone : MonoBehaviour
    {
        [Min(0)] public int ownerId = 1;
        [Tooltip("Supply ownership; independent of the visible face once placed.")]
        public int reserveOwnerId = 1;
        [HideInInspector] public bool twoSided;
        public StoneStatus status = StoneStatus.Reserve;
        public WalkPlayer Holder { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool IsFlipping { get; private set; }
        // For feedback only (StoneFeel). Rules never listen to these.
        public static event System.Action<CarryStone, Collision> Impacted;
        public static event System.Action<CarryStone> FlipStarted;
        public static event System.Action<CarryStone> FlipEnded;
        public static event System.Action<CarryStone> BecameConfirmed;
        public MotionOrigin Motion { get; private set; }
        public void RegisterPlayerMotion() => SetMotion(new MotionOrigin(true));
        // The motion of this stone's own release (put down or thrown). Any other cause knocks it.
        MotionOrigin releasedBy;
        void SetMotion(MotionOrigin origin)
        {
            Motion = origin;
            if (origin != null && origin != releasedBy) hand.Knock(confirmation.Cell);
        }
        readonly HandPlacement hand = new HandPlacement();
        // Put on the board by hand and not pushed into another cell since; see HandPlacement.
        public bool PlacedByHand => hand.Placed;
        readonly StoneConfirmation confirmation = new StoneConfirmation();
        // Recognized in one cell for long enough; see StoneConfirmation.
        public bool Confirmed => confirmation.Confirmed;
        // The cell this stone is confirmed in, or -1.
        public int ConfirmedCell => confirmation.Confirmed ? confirmation.Cell : -1;
        // Called by the board recognition only, once per sample, after it has set the
        // recognition text. cell is -1 when the stone is not recognized. centered: near enough the middle
        // of that cell to be confirmed. requirePlaced: only a stone put down by hand may be confirmed.
        // besideRival: next to a rival's stone (WalkBoardRecognition.requireRivalNeighbor).
        public void TickConfirmation(int cell, float deltaSeconds, float confirmSeconds, float loosenSeconds, bool centered = true, bool requirePlaced = false, bool besideRival = true)
        {
            bool was = Confirmed;
            bool placed = hand.Allows(cell);
            if (status != StoneStatus.OnBoard) confirmation.Reset();
            else confirmation.Tick(cell, IsFlipping, deltaSeconds, confirmSeconds, loosenSeconds, centered && besideRival && (placed || !requirePlaced));
            if (!Confirmed && cell >= 0 && status == StoneStatus.OnBoard)
            {
                if (requirePlaced && !placed) recognition += " / pushed in";
                else if (!besideRival) recognition += " / no rival beside it";
                else if (!centered) recognition += " / off the middle";
            }
            if (Confirmed && !was) BecameConfirmed?.Invoke(this);
            if (Confirmed) recognition += " / confirmed";
        }
        // Called by the capture controller only: a stone at the end of a line that captured is committed on the spot.
        public void ConfirmAt(int cell)
        {
            if (status != StoneStatus.OnBoard) return;
            bool was = Confirmed; confirmation.ConfirmNow(cell);
            if (Confirmed && !was) BecameConfirmed?.Invoke(this);
        }
        // How firmly the stone is held in its cell, 0 to 1. Held stones are heavier, and so harder to shove.
        public float Hold { get; private set; }
        float baseMass, holdFactor = 1, carriedWeight = 1;
        // Called by the board recognition only, after TickConfirmation.
        public void SetHold(float strength, float multiplier)
        {
            Hold = strength; holdFactor = (float)StoneHold.MassFactor(strength, multiplier); ApplyMass();
            if (Confirmed && multiplier > 1) recognition += ", hold " + Mathf.RoundToInt(strength * 100) + "%";
        }
        // Called by the holder only: a readied stone is handled as a lighter thing (see WalkPlayer). 1 is its own weight.
        public void SetCarriedWeight(float scale) { carriedWeight = scale; ApplyMass(); }
        void ApplyMass()
        {
            float mass = baseMass * (carriedWeight != 1 ? carriedWeight : holdFactor);
            if (!Mathf.Approximately(Body.mass, mass)) Body.mass = mass;
        }
        public void ReadUpperFace(Vector3 boardUp, float tolerance)
        {
            if (status == StoneStatus.OnBoard) ownerId = StoneFaces.Owner(Vector3.Dot(transform.up, boardUp), tolerance);
        }
        public void Flip(Vector3 up, Vector3 axis, float height, float duration)
        {
            if (IsFlipping || Body == null || Body.isKinematic || status != StoneStatus.OnBoard) return;
            SetMotion(new MotionOrigin(false));
            StartCoroutine(FlipBody(up, axis, height, duration));
            FlipStarted?.Invoke(this);
        }
        IEnumerator FlipBody(Vector3 up, Vector3 axis, float height, float duration)
        {
            IsFlipping = true; Body.WakeUp();
            // A player may be standing on it (players walk over stones): it turns through them.
            IgnorePlayers(true);
            Quaternion start = Body.rotation;
            float startHeight = Vector3.Dot(Body.position, up);
            float elapsed = 0;
            duration = Mathf.Max(.5f, duration);
            // A bounded physical motor: the body stays dynamic and collides throughout.
            while (elapsed < duration)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float rotationProgress = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .8f, t));
                Quaternion target = Quaternion.AngleAxis(180 * rotationProgress, axis) * start;
                Quaternion error = target * Quaternion.Inverse(Body.rotation);
                error.ToAngleAxis(out float degrees, out Vector3 direction);
                if (degrees > 180) degrees -= 360;
                if (!float.IsNaN(direction.x)) Body.angularVelocity = direction * Mathf.Clamp(degrees * Mathf.Deg2Rad * 20, -12, 12);
                float targetHeight = startHeight + height * Mathf.Sin(Mathf.PI * t);
                float vertical = Mathf.Clamp((targetHeight - Vector3.Dot(Body.position, up)) * 18, -8, 8);
                Body.linearVelocity += up * (vertical - Vector3.Dot(Body.linearVelocity, up));
            }
            Body.angularVelocity = Vector3.zero;
            IsFlipping = false; IgnorePlayers(false);
            FlipEnded?.Invoke(this);
        }
        List<CharacterController> ignoredPlayers;
        void IgnorePlayers(bool ignore)
        {
            if (ignore)
            {
                ignoredPlayers ??= new List<CharacterController>();
                foreach (var player in WalkPlayer.All) if (player != null && player.Controller != null) ignoredPlayers.Add(player.Controller);
            }
            if (ignoredPlayers == null) return;
            foreach (var controller in ignoredPlayers)
                if (controller != null) foreach (var shape in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(controller, shape, ignore);
            if (!ignore) ignoredPlayers.Clear();
        }
        // Stones never tip over (2026-12-01): only the capture flip turns one over. A stone may
        // lean, on another stone or as it lands, but no knock tips it past this many degrees.
        const float MaxTilt = 20;
        void FixedUpdate()
        {
            if (Body == null || Body.isKinematic || Holder != null || IsFlipping) return;
            Vector3 up = transform.up; if (up.y < 0) up = -up;
            float tilt = Vector3.Angle(up, Vector3.up);
            if (tilt <= MaxTilt) return;
            // Turning about this axis brings the face nearer level; the spin about it is replaced.
            Vector3 back = Vector3.Cross(up, Vector3.up).normalized;
            Vector3 spin = Body.angularVelocity;
            Body.angularVelocity = spin - back * Vector3.Dot(spin, back) + back * ((tilt - MaxTilt) * Mathf.Deg2Rad * 10);
        }
        // Half the stone's thickness: Unity's cylinder is 2 units tall, so it is the y scale.
        public float HalfThickness => transform.lossyScale.y;
        // Sliding into the middle of its cell after being confirmed (WalkBoardRecognition.snapToCenter).
        public bool IsSnapping { get; private set; }
        // Like the flip, a slide that is not the player's doing: what it bumps cannot capture.
        // The body stays dynamic and collides throughout; a stone in the way can stop it short.
        public void SnapTo(Vector3 target, float seconds)
        {
            if (IsFlipping || IsSnapping || Body == null || Body.isKinematic || status != StoneStatus.OnBoard) return;
            SetMotion(new MotionOrigin(false));
            StartCoroutine(SnapBody(target, Mathf.Max(.05f, seconds)));
        }
        IEnumerator SnapBody(Vector3 target, float seconds)
        {
            IsSnapping = true; Body.WakeUp();
            float elapsed = 0;
            // A little longer than asked, for a stone that was slowed on the way; then it gives up.
            while (elapsed < seconds + .25f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                if (status != StoneStatus.OnBoard || IsFlipping || Body.isKinematic) break;
                Vector3 offset = target - Body.position; offset.y = 0;
                if (offset.sqrMagnitude < .0004f) break;
                // Eased in: the speed that arrives exactly on time, never more than a brisk slide.
                float left = Mathf.Max(seconds - elapsed, Time.fixedDeltaTime * 2);
                Vector3 want = Vector3.ClampMagnitude(offset / left, 10);
                Body.linearVelocity = new Vector3(want.x, Body.linearVelocity.y, want.z);
            }
            if (Body != null && !Body.isKinematic) Body.linearVelocity = new Vector3(0, Body.linearVelocity.y, 0);
            IsSnapping = false;
        }
        readonly HashSet<Collider> boardContacts = new HashSet<Collider>();
        [SerializeField] string recognition = "Not checked";
        public bool TouchingBoard => boardContacts.Count > 0;
        public void SetRecognition(string value) => recognition = value;
        // Where the scene author put this stone; reserve stones return to these slots.
        public Vector3 HomePosition { get; private set; }
        public Quaternion HomeRotation { get; private set; }
        public bool HasReserveSlot { get; private set; }
        void Awake()
        {
            Body = GetComponent<Rigidbody>(); baseMass = Body.mass;
            HomePosition = transform.position; HomeRotation = transform.rotation;
            HasReserveSlot = status == StoneStatus.Reserve;
            // The opening stones count as put down by hand.
            if (status == StoneStatus.OnBoard) hand.Place();
        }
        // Called by CarryAuthority only.
        public void ReturnToReserve(Vector3 position, Quaternion rotation)
        {
            StopAllCoroutines(); IsFlipping = false; IsSnapping = false; IgnorePlayers(false); Motion = null; boardContacts.Clear(); confirmation.Reset(); hand.Clear();
            Holder = null; status = StoneStatus.Reserve; ownerId = reserveOwnerId;
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position; Body.rotation = rotation;
            Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero;
        }
        void OnCollisionEnter(Collision collision) { TrackBoardContact(collision); TrackMotion(collision); Impacted?.Invoke(this, collision); }
        void OnCollisionStay(Collision collision) { TrackBoardContact(collision); TrackMotion(collision); }
        void TrackMotion(Collision collision)
        {
            var other = collision.collider.GetComponentInParent<CarryStone>();
            if (other == null || other == this || collision.relativeVelocity.sqrMagnitude < .0064f) return;
            // A moving carried stone is also a deliberate tool for pushing another stone.
            if (Holder != null && Holder.HasManipulationInput && !IsFlipping) RegisterPlayerMotion();
            if (other.Holder != null && other.Holder.HasManipulationInput && !other.IsFlipping) other.RegisterPlayerMotion();
            var newest = MotionOrigin.Newest(Motion, other.Motion);
            if (newest == null) return;
            // The capture motor remains the cause of its own motion until it finishes.
            if (!IsFlipping && Motion != newest) SetMotion(newest);
            if (!other.IsFlipping && other.Motion != newest) other.SetMotion(newest);
        }
        void OnCollisionExit(Collision collision) => boardContacts.Remove(collision.collider);
        void TrackBoardContact(Collision collision)
        {
            if (collision.collider.GetComponent<RecognitionCell>() == null && collision.collider.GetComponent<BoardSurface>() == null) return;
            bool supported = false;
            foreach (var contact in collision.contacts)
                if (Vector3.Dot(contact.normal, collision.collider.transform.up) > .2f) { supported = true; break; }
            if (supported) boardContacts.Add(collision.collider);
            else boardContacts.Remove(collision.collider);
        }
        // A deactivated collider forgets what it ignored, so the list only needs emptying.
        void OnDisable() { StopAllCoroutines(); IsFlipping = false; ignoredPlayers?.Clear(); Motion = null; boardContacts.Clear(); confirmation.Reset(); }
        // The pickup rule without side effects; the aim highlight asks the same question.
        public bool CanClaim(WalkPlayer player, bool allowPlaced = false, bool allowOpponent = false, bool lockConfirmed = false)
        {
            if (player == null || !isActiveAndEnabled || Body == null || Holder != null || IsFlipping) return false;
            if (status == StoneStatus.Reserve) return reserveOwnerId == player.playerId;
            // A confirmed stone has to be knocked out of its cell before anyone can pick it up.
            if (status == StoneStatus.OnBoard)
                return allowPlaced && (allowOpponent || ownerId == player.playerId) && !(lockConfirmed && Confirmed);
            return false;
        }
        public bool TryClaim(WalkPlayer player, bool allowPlaced = false, bool allowOpponent = false, bool lockConfirmed = false)
        {
            if (!CanClaim(player, allowPlaced, allowOpponent, lockConfirmed)) return false;
            Holder = player; status = StoneStatus.Held; Body.WakeUp(); return true;
        }
        public void Release()
        {
            Holder = null; status = StoneStatus.OnBoard;
            // A released stone always starts loose, even if grabbed and dropped between two samples.
            confirmation.Reset();
            releasedBy = new MotionOrigin(true); hand.Place();
            SetMotion(releasedBy);
        }
    }
}
