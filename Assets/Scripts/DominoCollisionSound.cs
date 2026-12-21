using System.Collections.Generic;
using UnityEngine;

public class DominoCollisionSound : MonoBehaviour
{
    private Domino domino;
    private readonly List<Domino> contacts = new(1);

    private void Awake()
    {
        domino = GetComponentInParent<Domino>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!isActiveAndEnabled || !domino || !domino.HasStarted || domino.IsFading)
            return;

        // Both bodies receive the callback. Only the upstream domino owns this hit.
        var next = collision.collider.GetComponentInParent<Domino>();
        if (!next || next.IsFading || !domino.nextDominoes.Contains(next) || contacts.Contains(next))
            return;

        contacts.Add(next);
        var audio = DominoSoundManager.Instance;
        if (audio) audio.PlayCollision(collision.relativeVelocity.magnitude);
    }

    public void ResetContacts() => contacts.Clear();
}
