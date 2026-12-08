using UnityEngine; // Rigidbody2D, Collider2D, katmanlar ve zamanlayıcıları kullanmamızı sağlar.

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))] // Merminin fizik hareketi ve çarpışma alanı bileşenlerini zorunlu kılar.
public class EnemyProjectile : MonoBehaviour // Menzilli düşmanın düz ilerleyen ve çarpışınca yok olan mermisini yönetir.
{ // Sınıfın gövdesi burada başlar.
    [SerializeField, Min(0.1f)] private float speed = 8f; // Merminin saniyede kat edeceği dünya mesafesini belirler.
    [SerializeField, Min(0.1f)] private float lifetime = 5f; // Mermi çarpışma bulamazsa kaç saniye sonra yok olacağını belirler.
    [SerializeField, Min(0)] private int damage = 1; // Initialize çağrılmazsa kullanılacak varsayılan hasarı belirler.
    [SerializeField] private LayerMask obstacleLayer; // Mermiyi yok edecek duvar katmanlarını belirler.

    private Rigidbody2D body; // Merminin fizik hızını uygulayacak bileşeni tutar.
    private Transform ownerRoot; // Mermiyi atan düşmanın kökünü saklayarak kendine çarpmasını önler.
    private bool wasInitialized; // Düşman tarafından yön ve hasar atanıp atanmadığını belirtir.

    private void Awake() // Mermi oluşurken fizik ve çarpışma ayarlarını yapar.
    { // Awake metodunun gövdesi burada başlar.
        body = GetComponent<Rigidbody2D>(); // Aynı nesnedeki Rigidbody2D bileşenini alır.
        body.gravityScale = 0f; // Top-down oyunda yerçekiminin mermiyi aşağı çekmesini engeller.
        body.freezeRotation = true; // Çarpışmaların mermiyi döndürmesini engeller.
        GetComponent<Collider2D>().isTrigger = true; // Merminin çarpışma alanını trigger olarak ayarlar.
    } // Awake metodunun gövdesi burada biter.

    private void Start() // Mermi başlangıç ayarlarını tamamlar ve ömür sayacını başlatır.
    { // Start metodunun gövdesi burada başlar.
        if (!wasInitialized) body.linearVelocity = (Vector2)transform.right * speed; // Dışarıdan yön verilmediyse yerel sağ yönünde ilerletir.
        Destroy(gameObject, lifetime); // Çarpışma olmasa bile mermiyi süre dolunca temizler.
    } // Start metodunun gövdesi burada biter.

    public void Initialize(Vector2 direction, int projectileDamage, LayerMask walls, Transform owner) // Mermiyi oluşturan düşmandan çalışma değerlerini alır.
    { // Initialize metodunun gövdesi burada başlar.
        wasInitialized = true; // Varsayılan başlangıç yönünün hızı değiştirmesini önler.
        damage = projectileDamage; // Düşmanın saldırı hasarını mermiye aktarır.
        obstacleLayer = walls; // Düşmanın duvar katmanı ayarını mermiye aktarır.
        ownerRoot = owner != null ? owner.root : null; // Mermiyi atan nesnenin kökünü kendi vuruşlarından hariç tutmak için saklar.

        if (direction.sqrMagnitude < 0.001f) direction = transform.right; // Sıfır yön verilirse geçerli bir ileri yön seçer.
        direction.Normalize(); // Mermi hızının yönden bağımsız sabit kalmasını sağlar.
        transform.right = direction; // Görselin yerel sağ yönünü hareket yönüne çevirir.
        body.linearVelocity = direction * speed; // Mermiyi ayarlanan hızla hedef yönünde hareket ettirir.
    } // Initialize metodunun gövdesi burada biter.

    private void OnTriggerEnter2D(Collider2D other) // Mermi başka bir trigger veya collider'a değdiğinde çalışır.
    { // OnTriggerEnter2D metodunun gövdesi burada başlar.
        if (ownerRoot != null && other.transform.root == ownerRoot) return; // Mermiyi atan düşmanla temasını yok sayar.

        IDamageable damageable = other.GetComponentInParent<IDamageable>(); // Çarpılan nesnede veya üst nesnelerinde hasar arayüzü arar.
        if (damageable != null) // Çarpılan nesne hasar alabiliyorsa hasarı uygular.
        { // Hasar hedefi koşulunun gövdesi burada başlar.
            damageable.TakeDamage(damage); // Mermi hasarını hedefin kendi hasar metoduna iletir.
            Destroy(gameObject); // Hedefe çarptıktan sonra mermiyi yok eder.
            return; // Duvar kontrolünü çalıştırmadan metottan çıkar.
        } // Hasar hedefi koşulunun gövdesi burada biter.

        int otherLayerBit = 1 << other.gameObject.layer; // Çarpılan nesnenin katman bitini hesaplar.
        if ((obstacleLayer.value & otherLayerBit) != 0) Destroy(gameObject); // Nesne duvar katmanındaysa mermiyi yok eder.
    } // OnTriggerEnter2D metodunun gövdesi burada biter.
} // EnemyProjectile sınıfının gövdesi burada biter.
