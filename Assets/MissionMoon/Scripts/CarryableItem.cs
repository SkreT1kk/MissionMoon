using UnityEngine;

namespace MissionMoon
{
    public sealed class CarryableItem : MonoBehaviour
    {
        public string displayName;
        public bool canMineIron;
        public IronMaterial material;
        public SupplyItemId supplyItem;
        [Range(0, 1)] public float charge;
        public GameObject emptyVisual, filledVisual;
        GameObject baseModel, chargeVisual, chargeSource;
        float initialCharge;
        public Vector3 grip;
        public Vector3 gripAxis = Vector3.up;
        public Vector3 palmDirection = Vector3.left;
        public GameObject gripModel;
        public float gloveScale = 1;
        public Vector3 wrist = new Vector3(0,-.14f,-.05f);
        public Vector3 heldEuler;
        public float heldScale = 1;
        public Vector3 viewPosition = new Vector3(.29f,-.25f,.60f);
        public GameObject model;
        public bool Stored { get; private set; }
        Vector3 originalPosition;
        Quaternion originalRotation;
        Rigidbody body;
        Collider collision;
        Transform worldParent;
        Collider[] ignoredOwners;
        float restoreCollisionAt;
        float releaseRadius = .12f;
        float nextImpactSound;
        public float ReleaseRadius => releaseRadius;

        void Awake()
        {
            baseModel = model;
            initialCharge = charge;
            chargeSource = charge > .001f ? filledVisual : emptyVisual;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            worldParent = transform.parent;
            body = GetComponent<Rigidbody>();
            collision = GetComponent<Collider>();
            if (collision) releaseRadius = Mathf.Clamp(collision.bounds.extents.magnitude,.06f,.25f);
        }

        public void Store(Transform inventory)
        {
            if (!Stored) GameAudio.Play(AudioCue.Pickup);
            RestoreOwnerCollisions();
            Stored = true;
            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            if (collision) collision.enabled = false;
            transform.SetParent(inventory,true);
            gameObject.SetActive(false);
        }

        public void Drop(Vector3 position)
        {
            RestoreOwnerCollisions();
            Stored = false;
            transform.SetParent(worldParent,true);
            transform.SetPositionAndRotation(position,Quaternion.identity);
            gameObject.SetActive(true);
            if (collision) collision.enabled = true;
            if (body) body.isKinematic = false;
        }

        public void Throw(Vector3 center, Quaternion rotation, Vector3 velocity, Collider[] ownerColliders)
        {
            Drop(center);
            transform.rotation = rotation;
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            if (!collision) collision = GetComponent<Collider>();
            if (collision)
            {
                Physics.SyncTransforms();
                transform.position += center - collision.bounds.center;
            }
            body.useGravity = false; // FixedUpdate applies the same lunar gravity as normal drops.
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = velocity;
            body.angularVelocity = rotation * new Vector3(2.3f,1.1f,.7f);
            body.WakeUp();
            if (collision && ownerColliders != null)
            {
                ignoredOwners = ownerColliders;
                foreach (var owner in ignoredOwners)
                    if (owner && owner != collision) Physics.IgnoreCollision(collision,owner,true);
                restoreCollisionAt = Time.time + .25f;
            }
        }

        void RestoreOwnerCollisions()
        {
            if (collision && ignoredOwners != null)
                foreach (var owner in ignoredOwners)
                    if (owner && owner != collision) Physics.IgnoreCollision(collision,owner,false);
            ignoredOwners = null;
        }

        void OnDisable() { RestoreOwnerCollisions(); }

        void OnCollisionEnter(Collision hit)
        {
            if (Stored || Time.time < nextImpactSound || hit.relativeVelocity.magnitude < .35f) return;
            nextImpactSound = Time.time + .4f;
            GameAudio.Play(AudioCue.Drop, transform.position, Mathf.Clamp(hit.relativeVelocity.magnitude / 3, .25f, 1));
        }

        public void SetCharge(float value)
        {
            charge = Mathf.Clamp01(value);
            var source = charge > .001f ? filledVisual : emptyVisual;
            if (!source || !baseModel || source == chargeSource) return;
            chargeSource = source;
            if (chargeVisual) Destroy(chargeVisual);
            chargeVisual = Instantiate(source, baseModel.transform.parent);
            chargeVisual.transform.localPosition = baseModel.transform.localPosition;
            chargeVisual.transform.localRotation = baseModel.transform.localRotation;
            chargeVisual.transform.localScale = baseModel.transform.localScale;
            chargeVisual.SetActive(true);
            baseModel.SetActive(false);
            model = chargeVisual;
        }

        public void ResetItem()
        {
            if (chargeVisual) Destroy(chargeVisual);
            chargeVisual = null;
            model = baseModel;
            if (model) model.SetActive(true);
            charge = initialCharge;
            chargeSource = charge > .001f ? filledVisual : emptyVisual;
            RestoreOwnerCollisions();
            Stored = false;
            transform.SetParent(worldParent,true);
            transform.SetPositionAndRotation(originalPosition,originalRotation);
            gameObject.SetActive(true);
            if (collision) collision.enabled = true;
            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
        }

        void FixedUpdate()
        {
            if (ignoredOwners != null && Time.time >= restoreCollisionAt) RestoreOwnerCollisions();
            if (body && !body.isKinematic && !body.IsSleeping())
                body.AddForce(Vector3.down*1.62f,ForceMode.Acceleration);
        }
    }
}
