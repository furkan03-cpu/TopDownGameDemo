using System.Collections.Generic; // Aynı düşmanın bir saldırıda birden fazla kez vurulmasını önlemek için HashSet sağlar.
using UnityEngine; // Unity fizik sorguları, zaman, çizimler ve bileşenlerini kullanmamızı sağlar.
using UnityEngine.InputSystem; // Fare, J ve K girdilerini yeni Input System ile okur.

public class PlayerCombat : MonoBehaviour // Oyuncu saldırı girdisini ve önündeki yakın dövüş alanını yönetir.
{ // Sınıfın gövdesi burada başlar.
    [Header("Saldırı Ayarları")] // Saldırı hasarı, alanı ve bekleme süresini Inspector'da gruplar.
    [SerializeField, Min(0)] private int attackDamage = 20; // Her oyuncu saldırısında verilecek hasarı belirler.
    [SerializeField, Min(0.01f)] private float attackRange = 0.75f; // Saldırı alanı dairesinin yarıçapını belirler.
    [SerializeField, Min(0f)] private float attackOffset = 0.65f; // Alanı oyuncunun merkezinden baktığı yöne ne kadar öteye taşıyacağını belirler.
    [SerializeField, Min(0f)] private float attackCooldown = 0.35f; // İki oyuncu saldırısı arasında beklenecek süreyi belirler.
    [SerializeField] private Transform attackOrigin; // Atanırsa saldırı dairesinin merkezini belirleyen sahne noktasını tutar.
    [SerializeField] private LayerMask targetLayers = ~0; // Varsayılan olarak tüm katmanları tarar; Inspector'dan düşman katmanları seçilebilir.

    [Header("Kılıç Savurma Görseli")] // Saldırı anında gösterilecek geçici çizgi efektinin görünümünü gruplar.
    [SerializeField, Min(0.01f)] private float swordSwingDuration = 0.15f; // Kılıç savurma efektinin kaç saniye görünür kalacağını belirler.
    [SerializeField, Range(30f, 180f)] private float swordSwingAngle = 120f; // Kavisli çizginin oyuncunun baktığı yönün çevresinde kaplayacağı açıyı belirler.
    [SerializeField, Min(0.01f)] private float swordSwingWidth = 0.08f; // Çizginin dünya birimi cinsinden kalınlığını belirler.
    [SerializeField] private Color swordSwingColor = Color.white; // Efekt çizgisinin başlangıç rengini belirler.

    private InputAction movementAction; // Hareket yönünü okuyup oyuncunun baktığı son yönü bulur.
    private InputAction attackAction; // Sol tık, J veya K ile saldırı başlatan eylemi tutar.
    private LineRenderer swordSwingLine; // Kavisli saldırı çizgisini oluşturan LineRenderer bileşenini saklar.
    private Material swordSwingMaterial; // Runtime'da oluşturulan çizgi materyalini saklayıp sonradan temizler.
    private Vector2 facingDirection = Vector2.right; // Oyuncu henüz hareket etmediyse saldırının varsayılan yönünü sağ yapar.
    private float nextAttackTime; // Yeni saldırının yapılabileceği oyun zamanını saklar.
    private float swordSwingStartTime; // Görselin başladığı oyun zamanını solma hesabı için saklar.
    private bool isSwordSwingVisible; // Çizgi efektinin şu an ekranda gösterilip gösterilmediğini belirtir.
    private readonly HashSet<Component> hitTargets = new HashSet<Component>(); // Bu saldırıda vurulmuş hasar bileşenlerini tekrar vurmamak için tutar.

    private void Awake() // Oyuncu saldırı ve hareket giriş eylemlerini kod içinde oluşturur.
    { // Awake metodunun gövdesi burada başlar.
        movementAction = new InputAction("CombatMovement", InputActionType.Value); // Oyuncunun baktığı yön için iki eksenli hareket eylemi oluşturur.
        movementAction.AddCompositeBinding("2DVector") // WASD tuşlarını hareket yönü olarak bağlar.
            .With("Up", "<Keyboard>/w") // W tuşunu yukarı yönüne bağlar.
            .With("Down", "<Keyboard>/s") // S tuşunu aşağı yönüne bağlar.
            .With("Left", "<Keyboard>/a") // A tuşunu sol yönüne bağlar.
            .With("Right", "<Keyboard>/d"); // D tuşunu sağ yönüne bağlar.
        movementAction.AddCompositeBinding("2DVector") // Ok tuşlarını da alternatif hareket girdisi yapar.
            .With("Up", "<Keyboard>/upArrow") // Yukarı oku yukarı yönüne bağlar.
            .With("Down", "<Keyboard>/downArrow") // Aşağı oku aşağı yönüne bağlar.
            .With("Left", "<Keyboard>/leftArrow") // Sol oku sol yönüne bağlar.
            .With("Right", "<Keyboard>/rightArrow"); // Sağ oku sağ yönüne bağlar.
        movementAction.AddBinding("<Gamepad>/leftStick"); // Gamepad sol analoğunu bakış yönü girdisine bağlar.

        attackAction = new InputAction("Attack", InputActionType.Button); // Basılıp bırakılabilen saldırı eylemi oluşturur.
        attackAction.AddBinding("<Mouse>/leftButton"); // Sol fare tıklamasını saldırı eylemine bağlar.
        attackAction.AddBinding("<Keyboard>/j"); // J tuşunu saldırı eylemine bağlar.
        attackAction.AddBinding("<Keyboard>/k"); // K tuşunu alternatif saldırı eylemine bağlar.
        attackAction.performed += OnAttackPerformed; // Saldırı girdisi geldiğinde yakın dövüş metodunu çağırır.

        CreateSwordSwingVisual(); // Saldırı anında kullanılacak çizgi nesnesini oyun sırasında oluşturur.
    } // Awake metodunun gövdesi burada biter.

    private void OnEnable() // Bileşen etkinleşince yeni Input System eylemlerini açar.
    { // OnEnable metodunun gövdesi burada başlar.
        movementAction?.Enable(); // Hareket yönü eylemini etkinleştirir.
        attackAction?.Enable(); // Saldırı tuşlarını etkinleştirir.
    } // OnEnable metodunun gövdesi burada biter.

    private void OnDisable() // Bileşen devre dışı kalınca tuşları dinlemeyi bırakır.
    { // OnDisable metodunun gövdesi burada başlar.
        movementAction?.Disable(); // Hareket eylemini devre dışı bırakır.
        attackAction?.Disable(); // Saldırı eylemini devre dışı bırakır.
    } // OnDisable metodunun gövdesi burada biter.

    private void OnDestroy() // Nesne yok edilirken InputAction kaynaklarını serbest bırakır.
    { // OnDestroy metodunun gövdesi burada başlar.
        movementAction?.Dispose(); // Hareket eyleminin kullandığı kaynakları temizler.
        attackAction?.Dispose(); // Saldırı eyleminin kullandığı kaynakları temizler.
        if (swordSwingMaterial != null) Destroy(swordSwingMaterial); // Oluşturulan materyali sahnede sahipsiz kaynak bırakmadan siler.
    } // OnDestroy metodunun gövdesi burada biter.

    private void Update() // Hareket girdisi varsa oyuncunun son baktığı yönü günceller.
    { // Update metodunun gövdesi burada başlar.
        Vector2 movement = movementAction.ReadValue<Vector2>(); // Klavye veya gamepad hareket yönünü okur.
        if (movement.sqrMagnitude > 1f) movement.Normalize(); // Çapraz girdinin yön uzunluğunu birim değere indirger.
        if (movement.sqrMagnitude > 0.01f) facingDirection = movement.normalized; // Oyuncu hareket ederken saldırı için baktığı yönü günceller.
        UpdateSwordSwingVisual(); // Aktif çizginin solmasını günceller ve süresi dolunca gizler.
    } // Update metodunun gövdesi burada biter.

    private void OnAttackPerformed(InputAction.CallbackContext context) // Saldırı girdisi geldiğinde cooldown ve hedef kontrolünü yürütür.
    { // OnAttackPerformed metodunun gövdesi burada başlar.
        if (Time.time < nextAttackTime) return; // Saldırı bekleme süresi dolmadıysa yeni saldırıyı engeller.
        nextAttackTime = Time.time + attackCooldown; // Bir sonraki saldırının yapılabileceği zamanı kaydeder.

        Vector2 attackCenter = attackOrigin != null ? attackOrigin.position : (Vector2)transform.position + facingDirection * attackOffset; // Saldırı dairesinin özel noktadan veya oyuncunun önünden başlamasını sağlar.
        ShowSwordSwing(attackCenter); // Hasar taramasıyla aynı anda oyuncunun önünde kısa kılıç savurma yayı gösterir.
        Collider2D[] hits = Physics2D.OverlapCircleAll(attackCenter, attackRange, targetLayers); // Belirlenen daire ve katmanlardaki tüm collider'ları bulur.
        hitTargets.Clear(); // Yeni saldırı için önceki saldırının hedef listesini temizler.

        foreach (Collider2D hit in hits) // Saldırı alanına giren collider'ları tek tek inceler.
        { // foreach döngüsünün gövdesi burada başlar.
            IDamageable damageable = hit.GetComponentInParent<IDamageable>(); // Hedef collider'ında veya üst nesnelerinde hasar arayüzünü arar.
            Component damageComponent = damageable as Component; // Arayüzün Unity bileşenini tekrar vurmamak için alır.
            if (damageComponent == null || damageComponent.transform.root == transform.root) continue; // Hasar alamayan hedefi ve oyuncunun kendi hiyerarşisini atlar.
            if (!hitTargets.Add(damageComponent)) continue; // Aynı düşmanın birden çok collider'ı varsa ikinci vuruşunu engeller.
            damageable.TakeDamage(attackDamage); // Her geçerli hedefe ayarlanan saldırı hasarını uygular.
        } // foreach döngüsünün gövdesi burada biter.
    } // OnAttackPerformed metodunun gövdesi burada biter.

    private void CreateSwordSwingVisual() // Saldırı çizgisi için sahnede geçici bir LineRenderer nesnesi oluşturur.
    { // CreateSwordSwingVisual metodunun gövdesi burada başlar.
        GameObject visualObject = new GameObject("Sword Swing Visual"); // Efekti tutacak adlandırılmış sahne nesnesi oluşturur.
        visualObject.transform.SetParent(transform, false); // Efekt nesnesini oyuncunun alt nesnesi yapar.
        swordSwingLine = visualObject.AddComponent<LineRenderer>(); // Nesneye kavisli çizgi çizecek LineRenderer ekler.
        swordSwingLine.useWorldSpace = true; // Saldırı anındaki dünya koordinatlarının doğrudan kullanılmasını sağlar.
        swordSwingLine.loop = false; // Kavis çizgisinin uçlarının birleşmesini engeller.
        swordSwingLine.positionCount = 17; // Birbirine bağlanacak 16 çizgi parçası için 17 nokta ayırır.
        swordSwingLine.startWidth = swordSwingWidth; // Çizginin başlangıç kalınlığını Inspector değerine ayarlar.
        swordSwingLine.endWidth = swordSwingWidth; // Çizginin bitiş kalınlığını Inspector değerine ayarlar.
        swordSwingLine.startColor = swordSwingColor; // Çizginin başlangıç rengini Inspector değerine ayarlar.
        swordSwingLine.endColor = swordSwingColor; // Çizginin bitiş rengini Inspector değerine ayarlar.
        SpriteRenderer characterRenderer = GetComponentInChildren<SpriteRenderer>(); // Oyuncu görselinin render sırasını bulmaya çalışır.
        if (characterRenderer != null) // Oyuncuda SpriteRenderer varsa efekti onunla aynı sorting layer'a yerleştirir.
        { // SpriteRenderer koşulunun gövdesi burada başlar.
            swordSwingLine.sortingLayerName = characterRenderer.sortingLayerName; // Efekti oyuncu görseliyle aynı sorting layer'a koyar.
            swordSwingLine.sortingOrder = characterRenderer.sortingOrder + 1; // Efekti oyuncu görselinin bir sıra üstüne çizer.
        } // SpriteRenderer koşulunun gövdesi burada biter.
        else swordSwingLine.sortingOrder = 100; // SpriteRenderer yoksa yaygın görsellerin üstünde çizilmesine yardımcı olur.
        Shader lineShader = Shader.Find("Sprites/Default"); // 2D sprite'larla uyumlu basit çizgi shader'ını bulur.
        if (lineShader != null) // Shader projede mevcutsa çizgi materyalini oluşturur.
        { // Shader koşulunun gövdesi burada başlar.
            swordSwingMaterial = new Material(lineShader); // Efektin kendisine ait materyal oluşturur.
            swordSwingLine.material = swordSwingMaterial; // Oluşturulan materyali çizgiye atar.
        } // Shader koşulunun gövdesi burada biter.
        swordSwingLine.enabled = false; // Saldırı yapılana kadar çizginin görünmesini engeller.
    } // CreateSwordSwingVisual metodunun gövdesi burada biter.

    private void ShowSwordSwing(Vector2 center) // Oyuncunun baktığı yöne dönük kavisli saldırı çizgisini görünür yapar.
    { // ShowSwordSwing metodunun gövdesi burada başlar.
        if (swordSwingLine == null) return; // Görsel bileşeni oluşturulamadıysa saldırı kodunun çalışmaya devam etmesini sağlar.
        int segmentCount = swordSwingLine.positionCount - 1; // Kavis üzerindeki çizgi parçalarının sayısını bulur.
        float facingAngle = Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg; // Oyuncunun baktığı yönü dereceye çevirir.
        float startAngle = facingAngle - swordSwingAngle * 0.5f; // Kavis açısının başlangıç yönünü hesaplar.
        float radius = Mathf.Max(attackRange, attackOffset); // Görselin saldırı alanından küçük kalmamasını sağlar.

        for (int index = 0; index <= segmentCount; index++) // Kavis üzerindeki tüm çizgi noktalarını hesaplar.
        { // for döngüsünün gövdesi burada başlar.
            float progress = index / (float)segmentCount; // Bu noktanın kavis üzerindeki 0-1 oranını hesaplar.
            float angle = (startAngle + swordSwingAngle * progress) * Mathf.Deg2Rad; // Noktanın açısını radyana çevirir.
            Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius; // Kavis üzerindeki dünya koordinatlı noktayı bulur.
            swordSwingLine.SetPosition(index, point); // Hesaplanan noktayı LineRenderer'a yazar.
        } // for döngüsünün gövdesi burada biter.

        swordSwingLine.startWidth = swordSwingWidth; // Efekt başlarken çizgi kalınlığını güncel Inspector değeriyle eşitler.
        swordSwingLine.endWidth = swordSwingWidth; // Efekt başlarken çizginin diğer ucunu da aynı kalınlığa ayarlar.
        swordSwingLine.startColor = swordSwingColor; // Önceki saldırıdan kalan soluk rengi sıfırlayıp başlangıç rengini uygular.
        swordSwingLine.endColor = swordSwingColor; // Önceki saldırıdan kalan soluk rengi bitiş renginde de sıfırlar.
        swordSwingStartTime = Time.time; // Solma hesabının başlangıç zamanını kaydeder.
        isSwordSwingVisible = true; // Efektin Update içinde güncellenmesini sağlar.
        swordSwingLine.enabled = true; // Kavis çizgisini ekranda görünür yapar.
    } // ShowSwordSwing metodunun gövdesi burada biter.

    private void UpdateSwordSwingVisual() // Efektin alpha değerini azaltır ve süresi dolunca çizgiyi kapatır.
    { // UpdateSwordSwingVisual metodunun gövdesi burada başlar.
        if (!isSwordSwingVisible || swordSwingLine == null) return; // Görünür efekt yoksa gereksiz işlem yapmadan çıkar.
        float duration = Mathf.Max(0.01f, swordSwingDuration); // Inspector değeri değişse bile sıfıra bölme ve anında kapanmayı önler.
        float elapsed = Time.time - swordSwingStartTime; // Efekt başladığından beri geçen süreyi hesaplar.
        if (elapsed >= duration) // Efektin gösterim süresi dolmuş mu kontrol eder.
        { // Süre dolma koşulunun gövdesi burada başlar.
            swordSwingLine.enabled = false; // Görsel çizgiyi kapatır.
            isSwordSwingVisible = false; // Efektin artık güncellenmesine gerek olmadığını işaretler.
            return; // Renk hesabına devam etmeden metottan çıkar.
        } // Süre dolma koşulunun gövdesi burada biter.

        Color fadedColor = swordSwingColor; // Inspector'daki temel efekt rengini solma hesabı için kopyalar.
        fadedColor.a *= 1f - elapsed / duration; // Süre geçtikçe saydamlığı azaltır.
        swordSwingLine.startColor = fadedColor; // Solmuş rengi çizginin başlangıcına uygular.
        swordSwingLine.endColor = fadedColor; // Solmuş rengi çizginin bitişine uygular.
    } // UpdateSwordSwingVisual metodunun gövdesi burada biter.

    private void OnDrawGizmosSelected() // Scene ekranında seçili oyuncunun saldırı alanını önizler.
    { // OnDrawGizmosSelected metodunun gövdesi burada başlar.
        Vector2 attackCenter = attackOrigin != null ? attackOrigin.position : (Vector2)transform.position + facingDirection * attackOffset; // Oyun saldırısıyla aynı merkez konumunu hesaplar.
        Gizmos.color = Color.red; // Saldırı alanını kırmızı gösterir.
        Gizmos.DrawWireSphere(attackCenter, attackRange); // Saldırı menzilini Scene görünümünde daire olarak çizer.
    } // OnDrawGizmosSelected metodunun gövdesi burada biter.
} // PlayerCombat sınıfının gövdesi burada biter.
