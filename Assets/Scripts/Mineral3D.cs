using UnityEngine;

public class Mineral3D : MonoBehaviour
{
    public MineralType mineralType = MineralType.Gold;
    public Color mineralColor = Color.yellow; // Vàng mặc định
    public bool IsCollected { get; private set; } = false;

    private Vector3 _baseLocalPosition;
    private float _bobPhase;
    private bool _motionInitialized;

    private void Start()
    {
        _baseLocalPosition = transform.localPosition;
        _bobPhase = (_baseLocalPosition.x * 1.7f + _baseLocalPosition.z * 2.3f);
        _motionInitialized = true;

        // Gán màu cho khối khoáng sản
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.material.color = mineralColor;
            mr.material.SetColor("_BaseColor", mineralColor);
        }
    }

    private void Update()
    {
        if (IsCollected || !_motionInitialized) return;

        transform.Rotate(Vector3.up, 55f * Time.deltaTime, Space.Self);
        Vector3 pos = _baseLocalPosition;
        pos.y += Mathf.Sin(Time.time * 2.8f + _bobPhase) * 0.045f;
        transform.localPosition = pos;
    }

    public void Collect()
    {
        IsCollected = true;
        AudioManager.PlaySfx(SfxId.Pickup);
        GameVfxManager.SpawnMineralPickupBurst(transform.position, mineralColor);

        // Báo cho Spawner biết đã ăn 1 cục
        if (MineralSpawner3D.Instance != null)
        {
            MineralSpawner3D.Instance.OnMineralEaten();
        }

        Destroy(gameObject);
    }
}
