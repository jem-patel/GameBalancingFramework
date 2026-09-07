using UnityEngine;
using System.Collections.Generic;

public class TransformSnapshotResetter : MonoBehaviour, IResettable
{
    private class TransformData
    {
        public Transform transform;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 localScale;
        public Rigidbody rb;
    }

    private List<TransformData> transformDataList = new();

    private void Awake()
    {
        foreach (var t in GetComponentsInChildren<Transform>(includeInactive: true))
        {
            transformDataList.Add(new TransformData
            {
                transform = t,
                position = t.position,
                rotation = t.rotation,
                localScale = t.localScale,
                rb = t.GetComponent<Rigidbody>()
            });
        }
    }

    public void ResetState()
    {
        foreach (var data in transformDataList)
        {
            if (data.transform == null) continue;

            data.transform.position = data.position;
            data.transform.rotation = data.rotation;
            data.transform.localScale = data.localScale;

            if (data.rb != null)
            {
                if (!data.rb.isKinematic)
                {
#if UNITY_6000_0_OR_NEWER
                    data.rb.linearVelocity = Vector3.zero;
#else
                    data.rb.velocity = Vector3.zero;
#endif
                    data.rb.angularVelocity = Vector3.zero;
                }

                data.rb.Sleep();
            }
        }
    }
}
