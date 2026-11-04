using UnityEngine;

namespace MissionMoon
{
    public sealed class CarryableItem : MonoBehaviour
    {
        public string displayName;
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

        void Awake()
        {
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            worldParent = transform.parent;
            body = GetComponent<Rigidbody>();
            collision = GetComponent<Collider>();
        }

        public void Store(Transform inventory)
        {
            Stored = true;
            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
            }
            if (collision) collision.enabled = false;
            transform.SetParent(inventory,true);
            gameObject.SetActive(false);
        }

        public void Drop(Vector3 position)
        {
            Stored = false;
            transform.SetParent(worldParent,true);
            transform.SetPositionAndRotation(position,Quaternion.identity);
            gameObject.SetActive(true);
            if (collision) collision.enabled = true;
            if (body) body.isKinematic = false;
        }

        public void ResetItem()
        {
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
                body.isKinematic = true;
            }
        }

        void FixedUpdate()
        {
            if (body && !body.isKinematic && !body.IsSleeping())
                body.AddForce(Vector3.down*1.62f,ForceMode.Acceleration);
        }
    }
}
