using UnityEngine;
using UnityEngine.AI;

public class ShapeshifterNPC : MonoBehaviour
{
    [Header("Ngo?i hình")]
    public GameObject normalVisual;
    public GameObject mutantVisual;

    [Header("Th?i gian bi?n d? khi ??ng ki?m tra")]
    public float mutateDelay = 5f;
    public bool isInspecting = false;

    [Header("Âm thanh & Jumpscare")]
    public AudioSource audioSource;
    public AudioClip mutateSound;
    public GameObject jumpscareObject;

    private float inspectTimer = 0f;
    private bool hasMutated = false;

    void Start()
    {
        if (normalVisual != null) normalVisual.SetActive(true);
        if (mutantVisual != null) mutantVisual.SetActive(false);
        if (jumpscareObject != null) jumpscareObject.SetActive(false);
    }

    void Update()
    {
        if (!isInspecting || hasMutated) return;

        inspectTimer += Time.deltaTime;
        if (inspectTimer >= mutateDelay)
        {
            Mutate();
        }
    }

    // G?i hàm này khi NPC ?i t?i khu v?c ki?m tra (InspectionZone)
    public void StartInspection()
    {
        isInspecting = true;
        inspectTimer = 0f;
    }

    // G?i hàm này khi ?u?i NPC ?i (Dismiss) ho?c cho qua (Pass)
    public void StopInspection()
    {
        isInspecting = false;
    }

    public void Mutate()
    {
        hasMutated = true;

        if (normalVisual != null) normalVisual.SetActive(false);
        if (mutantVisual != null) mutantVisual.SetActive(true);

        if (audioSource != null && mutateSound != null)
        {
            audioSource.PlayOneShot(mutateSound);
        }
    }

    // G?i khi ng??i ch?i b?m nh?m nút cho qua (Pass) sau khi nó ?ã bi?n d?
    public void TriggerJumpscare()
    {
        if (jumpscareObject != null)
        {
            jumpscareObject.SetActive(true);
        }
        gameObject.SetActive(false);
    }
}