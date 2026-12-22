using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// No Stay events on purpose: an OnCollisionStay/OnTriggerStay method makes Unity report every
// touching contact on every physics step, even when nothing listens to the event.
public class OnCollistionTriggerEvent : MonoBehaviour
{
    public UnityEvent<Collision> onCollisionEnter;
    public UnityEvent<Collision> onCollisionExit;
    public UnityEvent<Collider> onTriggerEnter;
    public UnityEvent<Collider> onTriggerExit;

    private void OnCollisionEnter(Collision collision)
    {
        onCollisionEnter?.Invoke(collision);
    }

    private void OnCollisionExit(Collision collision)
    {
        onCollisionExit?.Invoke(collision);
    }

    private void OnTriggerEnter(Collider other)
    {
        onTriggerEnter?.Invoke(other);
    }

    private void OnTriggerExit(Collider other)
    {
        onTriggerExit?.Invoke(other);
    }
}
