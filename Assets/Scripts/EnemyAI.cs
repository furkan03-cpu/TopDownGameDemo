using System.Collections.Generic; // Hesaplanan A* yol noktalarını saklamak için List sağlar.
using UnityEngine; // Unity fiziği, çizimler, zaman ve oyun bileşenlerini kullanmamızı sağlar.

public class EnemyAI : MonoBehaviour, IDamageable // Düşman durum makinesini çalıştırır ve oyuncu saldırılarından hasar alabilir.
{ // Sınıfın gövdesi burada başlar.
    public enum EnemyState // Düşmanın davranış durumlarını açık isimlerle listeler.
    { // Enum değerlerinin gövdesi burada başlar.
        Patrol, // Düşmanın belirlenmiş devriye noktaları arasında dolaştığını belirtir.
        Chase, // Düşmanın son görülen oyuncu konumuna doğru ilerlediğini belirtir.
        Attack, // Düşmanın menzildeki oyuncuya saldırdığını belirtir.
        Flee // Düşmanın düşük canla oyuncudan uzaklaştığını belirtir.
    } // EnemyState enum'unun gövdesi burada biter.

    [Header("Düşman Tanımları")] // Durum makinesi ve veri asset'i ayarlarını Inspector'da gruplar.
    [SerializeField] private EnemyData enemyData; // Hız, can, menzil ve hasar değerlerini sağlayan ScriptableObject'i tutar.
    [SerializeField] private Transform player; // Düşmanın algılayıp saldıracağı oyuncu Transform'unu tutar.
    [SerializeField] private bool isRangedEnemy; // İşaretliyse düşmanın mermi atmasını ve düşük canda kaçmasını sağlar.
    [SerializeField] private LayerMask obstacleLayer; // Görüş hattını kesen duvar katmanlarını belirler.

    [Header("Devriye ve Yol Bulma")] // Devriye rotası ve A* arama ayarlarını Inspector'da gruplar.
    [SerializeField] private Transform[] patrolPoints; // Devriye sırasında sırayla gidilecek sahne noktalarını tutar.
    [SerializeField] private SimpleAStarPathfinder pathfinder; // Duvarların çevresinde yol bulacak A* bileşenini tutar.
    [SerializeField, Min(0.05f)] private float pathRefreshInterval = 0.3f; // Oyuncu hareket ederken A* yolunun kaç saniyede bir yenileneceğini belirler.
    [SerializeField, Min(0.01f)] private float waypointTolerance = 0.12f; // Yol noktasına varılmış sayılacak mesafeyi belirler.

    [Header("Menzilli Saldırı ve Kaçış")] // Mermi üretme ve kaçış ayarlarını Inspector'da gruplar.
    [SerializeField] private GameObject projectilePrefab; // Menzilli düşmanın oluşturacağı EnemyProjectile prefab'ını tutar.
    [SerializeField] private Transform projectileSpawnPoint; // Merminin çıkacağı noktayı tutar; boşsa düşman konumu kullanılır.
    [SerializeField, Min(0.1f)] private float fleeDistance = 3f; // Her fizik adımında kaçış yönünde hedeflenecek mesafeyi belirler.

    public EnemyState CurrentState { get; private set; } = EnemyState.Patrol; // Düşmanın o anki davranış durumunu dışarıya salt okunur sunar.
    public int CurrentHealth { get; private set; } // Düşmanın kalan canını saklar ve diğer bileşenlere gösterir.

    private Rigidbody2D body; // Düşmanın fizik hareketini yapan Rigidbody2D bileşenini tutar.
    private Vector2 lastKnownPlayerPosition; // Görüş hattı kaybolduğunda gidilecek son görülen oyuncu konumunu saklar.
    private Vector2 movementTarget; // Fizik adımında düşmanın ilerleyeceği hedef konumu saklar.
    private float movementSpeed; // O anki durum için kullanılacak hareket hızını saklar.
    private float nextAttackTime; // Bir sonraki saldırının yapılabileceği oyun zamanını saklar.
    private float nextPathRefreshTime; // Yeni A* yolunun hesaplanabileceği oyun zamanını saklar.
    private int patrolIndex; // Sıradaki devriye noktası dizinini tutar.
    private bool hasSeenPlayer; // Oyuncunun en az bir kez algılanıp son konumunun kaydedildiğini belirtir.
    private bool shouldMove; // Geçerli fizik adımında düşmanın hareket etmesi gerekip gerekmediğini belirtir.
    private bool isDead; // Ölüm işleminin birden fazla kez çalışmasını engeller.
    private readonly List<Vector2> currentPath = new List<Vector2>(); // Son hesaplanan A* yol noktalarını sıralı olarak saklar.
    private int pathIndex; // Düşmanın takip ettiği yol üzerindeki sıradaki noktayı tutar.

    private void Awake() // Düşman başlarken fizik, başlangıç canı ve otomatik referansları ayarlar.
    { // Awake metodunun gövdesi burada başlar.
        body = GetComponent<Rigidbody2D>(); // Aynı nesnedeki Rigidbody2D bileşenini alır.
        if (pathfinder == null) pathfinder = GetComponent<SimpleAStarPathfinder>(); // Inspector'da verilmemişse aynı nesnede A* bileşeni arar.
        CurrentHealth = enemyData != null ? enemyData.maxHealth : 1; // EnemyData varsa maksimum canla, yoksa güvenli varsayılan canla başlatır.
        lastKnownPlayerPosition = transform.position; // Oyuncu henüz görülmediyse son bilinen konumu düşmanın bulunduğu yerde başlatır.
        CurrentState = EnemyState.Patrol; // Başlangıç davranışını devriye olarak ayarlar.
    } // Awake metodunun gövdesi burada biter.

    private void Update() // Oyuncu algısını ve durum makinesinin kararlarını her karede günceller.
    { // Update metodunun gövdesi burada başlar.
        shouldMove = false; // Bu karede yeni bir hareket hedefi belirlenene kadar hareket isteğini kapatır.
        if (enemyData == null || player == null || isDead) return; // Zorunlu referanslar eksikse veya düşman öldüyse işlem yapmaz.

        bool canSeePlayer = CanSeePlayer(); // Mesafeyi ve duvar engelini kontrol ederek oyuncunun görünür olup olmadığını bulur.
        if (canSeePlayer) // Oyuncu bu karede görüş alanındaysa son konumunu günceller.
        { // Görüş koşulunun gövdesi burada başlar.
            lastKnownPlayerPosition = player.position; // Görüş kaybolursa kullanılacak en güncel oyuncu konumunu kaydeder.
            hasSeenPlayer = true; // Oyuncunun artık en az bir kez bulunduğunu işaretler.
        } // Görüş koşulunun gövdesi burada biter.

        if (isRangedEnemy && CurrentHealth <= enemyData.maxHealth * enemyData.fleeHealthPercentage) // Menzilli düşmanın canı kaçış eşiğine inmiş mi kontrol eder.
        { // Kaçış koşulunun gövdesi burada başlar.
            CurrentState = EnemyState.Flee; // Düşmanı kaçış durumuna geçirir.
            HandleFlee(); // Oyuncudan uzağa hareket hedefi belirler.
            return; // Bu karede başka bir durumun çalışmasını önler.
        } // Kaçış koşulunun gövdesi burada biter.

        switch (CurrentState) // Geçerli duruma göre uygun davranış metodunu seçer.
        { // switch bloğunun gövdesi burada başlar.
            case EnemyState.Patrol: // Düşman devriye durumundaysa bu kolu çalıştırır.
                if (canSeePlayer) CurrentState = EnemyState.Chase; // Oyuncu algılanırsa kovalamaya geçer.
                if (CurrentState == EnemyState.Patrol) HandlePatrol(); // Hâlâ devriyedeyse sıradaki devriye noktasına yürür.
                else HandleChase(); // Durum kovalamaya dönüştüyse aynı karede hedefe ilerler.
                break; // Bu durum kolunun tamamlandığını belirtir.

            case EnemyState.Chase: // Düşman kovalama durumundaysa bu kolu çalıştırır.
                if (canSeePlayer && Vector2.Distance(transform.position, player.position) <= enemyData.attackRange) // Görüş varsa ve oyuncu saldırı menzilindeyse saldırmaya geçer.
                { // Menzil koşulunun gövdesi burada başlar.
                    CurrentState = EnemyState.Attack; // Durumu saldırı olarak değiştirir.
                    HandleAttack(); // Oyuncuya saldırmayı dener.
                } // Menzil koşulunun gövdesi burada biter.
                else if (hasSeenPlayer && !canSeePlayer && Vector2.Distance(transform.position, lastKnownPlayerPosition) <= waypointTolerance) // Oyuncu görünmüyorsa ve son konuma ulaşıldıysa aramayı bitirir.
                { // Son konum koşulunun gövdesi burada başlar.
                    CurrentState = EnemyState.Patrol; // Düşmanı devriye durumuna geri döndürür.
                    HandlePatrol(); // Devriyeye kaldığı yerden devam eder.
                } // Son konum koşulunun gövdesi burada biter.
                else HandleChase(); // Görüş hattı kaybolsa bile son görülen konuma veya güncel hedefe doğru ilerler.
                break; // Bu durum kolunun tamamlandığını belirtir.

            case EnemyState.Attack: // Düşman saldırı durumundaysa bu kolu çalıştırır.
                if (canSeePlayer && Vector2.Distance(transform.position, player.position) <= enemyData.attackRange) HandleAttack(); // Oyuncu görünür ve menzildeyse saldırıyı sürdürür.
                else // Oyuncu menzilden çıktıysa veya duvar arkasına geçtiyse kovalamaya döner.
                { // else koşulunun gövdesi burada başlar.
                    CurrentState = EnemyState.Chase; // Düşmanı tekrar kovalama durumuna geçirir.
                    HandleChase(); // Yeni hedefe doğru ilerlemeyi başlatır.
                } // else koşulunun gövdesi burada biter.
                break; // Bu durum kolunun tamamlandığını belirtir.

            case EnemyState.Flee: // Can eşiği aşılmışsa düşmanın normale dönmesini sağlar.
                CurrentState = EnemyState.Patrol; // Kaçış gerekmiyorsa devriyeye geri döner.
                HandlePatrol(); // Devriye rotasına doğru hareket eder.
                break; // Bu durum kolunun tamamlandığını belirtir.
        } // switch bloğunun gövdesi burada biter.
    } // Update metodunun gövdesi burada biter.

    private void FixedUpdate() // Rigidbody2D hareketini sabit fizik aralığında uygular.
    { // FixedUpdate metodunun gövdesi burada başlar.
        if (body == null || !shouldMove) return; // Fizik bileşeni yoksa veya bu kare için hedef belirlenmediyse çıkar.
        Vector2 nextPosition = Vector2.MoveTowards(body.position, movementTarget, movementSpeed * Time.fixedDeltaTime); // Hedefe doğru hızla sınırlı yeni fizik konumunu hesaplar.
        body.MovePosition(nextPosition); // Rigidbody2D'yi çarpışma çözümlemesine uygun biçimde hareket ettirir.
    } // FixedUpdate metodunun gövdesi burada biter.

    private bool CanSeePlayer() // Oyuncunun algılama mesafesinde ve arada duvar olmadan görünür olup olmadığını bulur.
    { // CanSeePlayer metodunun gövdesi burada başlar.
        if (enemyData == null || player == null) return false; // Gerekli referanslar yoksa görüş hesabını güvenle başarısız sayar.
        Vector2 origin = transform.position; // Görüş ışınının çıkış noktasını düşmanın konumuna ayarlar.
        Vector2 direction = (Vector2)player.position - origin; // Düşmandan oyuncuya giden yön vektörünü hesaplar.
        float distance = direction.magnitude; // İki nesne arasındaki mesafeyi hesaplar.
        if (distance > enemyData.detectionRange) return false; // Oyuncu algılama menzili dışındaysa görünmüyor kabul eder.
        if (distance <= 0.001f) return true; // Oyuncu aynı konumdaysa sıfır uzunluklu ışın göndermeden görünür kabul eder.
        RaycastHit2D hit = Physics2D.Raycast(origin, direction.normalized, distance, obstacleLayer); // Aradaki engel katmanlarını ışınla sorgular.
        return hit.collider == null; // Işın hiçbir duvara çarpmadıysa oyuncunun görüşte olduğunu bildirir.
    } // CanSeePlayer metodunun gövdesi burada biter.

    private void HandlePatrol() // Devriye hedefini seçer ve patrol hızında hareket isteği oluşturur.
    { // HandlePatrol metodunun gövdesi burada başlar.
        if (patrolPoints == null || patrolPoints.Length == 0) return; // Devriye noktası tanımlanmamışsa bulunduğu yerde bekler.
        if (patrolPoints[patrolIndex] == null) // Sıradaki nokta silinmişse dizide ilerlemeyi sağlar.
        { // Null nokta koşulunun gövdesi burada başlar.
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length; // Bir sonraki noktaya döngüsel olarak geçer.
            return; // Yeni hedefi bir sonraki karede ele alır.
        } // Null nokta koşulunun gövdesi burada biter.
        Vector2 target = patrolPoints[patrolIndex].position; // Sıradaki devriye noktasının dünya konumunu alır.
        if (Vector2.Distance(transform.position, target) <= waypointTolerance) // Düşman hedef noktaya yeterince yaklaştı mı kontrol eder.
        { // Noktaya varma koşulunun gövdesi burada başlar.
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length; // Sıradaki devriye noktasını seçer.
            if (patrolPoints[patrolIndex] == null) return; // Yeni sıradaki nokta boşsa bu karede hareket hedefi belirlemez.
            target = patrolPoints[patrolIndex].position; // Yeni devriye noktasının konumunu hedef yapar.
        } // Noktaya varma koşulunun gövdesi burada biter.
        SetMovementTarget(target, enemyData.patrolSpeed); // Devriye konumuna patrol hızıyla ilerleme isteği verir.
    } // HandlePatrol metodunun gövdesi burada biter.

    private void HandleChase() // Oyuncunun veya son görülen konumun yolunu bulup kovalamayı yürütür.
    { // HandleChase metodunun gövdesi burada başlar.
        Vector2 target = hasSeenPlayer ? lastKnownPlayerPosition : player.position; // Oyuncu görüldüyse son bilinen, değilse mevcut konumu hedef alır.
        if (isRangedEnemy && Vector2.Distance(transform.position, target) > enemyData.attackRange) // Menzilli düşmanın saldırı mesafesine yaklaşma hedefini belirler.
        { // Menzilli yaklaşma koşulunun gövdesi burada başlar.
            Vector2 awayFromPlayer = ((Vector2)transform.position - target).normalized; // Oyuncudan düşmana doğru yönü hesaplar.
            target += awayFromPlayer * enemyData.attackRange * 0.8f; // Oyuncunun hemen yanına değil, saldırı menzili içine konum hedefler.
        } // Menzilli yaklaşma koşulunun gövdesi burada biter.

        if (pathfinder == null) // A* bileşeni bağlanmadıysa doğrudan hedefe ilerleme yedeğini kullanır.
        { // A* eksik koşulunun gövdesi burada başlar.
            SetMovementTarget(target, enemyData.chaseSpeed); // Hedefe duvar dolaşmadan ilerlemeyi dener.
            return; // Bu kare için kovalamayı tamamlar.
        } // A* eksik koşulunun gövdesi burada biter.

        if (Time.time >= nextPathRefreshTime) // Yol yenileme zamanı geldiyse yeni A* araması yapar.
        { // Yol yenileme koşulunun gövdesi burada başlar.
            currentPath.Clear(); // Eski hedef için hesaplanan yol noktalarını siler.
            currentPath.AddRange(pathfinder.FindPath(transform.position, target)); // Mevcut düşman konumundan yeni hedefe A* yolunu ekler.
            pathIndex = 0; // Yeni yolun ilk noktasından başlamayı sağlar.
            nextPathRefreshTime = Time.time + pathRefreshInterval; // Bir sonraki yol aramasının zamanını belirler.
        } // Yol yenileme koşulunun gövdesi burada biter.

        while (pathIndex < currentPath.Count && Vector2.Distance(transform.position, currentPath[pathIndex]) <= waypointTolerance) pathIndex++; // Ulaşılmış yol noktalarını geçer.
        if (pathIndex < currentPath.Count) SetMovementTarget(currentPath[pathIndex], enemyData.chaseSpeed); // Yol üzerindeki sıradaki noktaya chase hızıyla ilerler.
    } // HandleChase metodunun gövdesi burada biter.

    private void HandleAttack() // Saldırı cooldown'ı dolduysa yakın dövüş veya mermi saldırısı yapar.
    { // HandleAttack metodunun gövdesi burada başlar.
        shouldMove = false; // Saldırı sırasında düşmanın hareket etmesini durdurur.
        if (Time.time < nextAttackTime) return; // Saldırı bekleme süresi bitmediyse bu karede tekrar saldırmaz.
        nextAttackTime = Time.time + enemyData.attackCooldown; // Bir sonraki saldırı zamanını kaydeder.

        if (!isRangedEnemy) // Düşman yakın dövüşçüyse hasarı oyuncuya doğrudan iletir.
        { // Yakın dövüş koşulunun gövdesi burada başlar.
            IDamageable damageable = player.GetComponentInParent<IDamageable>(); // Oyuncu nesnesinde veya üst nesnelerinde hasar arayüzünü bulur.
            if (damageable != null) damageable.TakeDamage(enemyData.attackDamage); // Hasar arayüzü varsa ayarlanan saldırı hasarını uygular.
            return; // Yakın dövüş saldırısını tamamlar.
        } // Yakın dövüş koşulunun gövdesi burada biter.

        if (projectilePrefab == null) // Mermi prefab'ı verilmemişse hatalı yapılandırmayı bildirir.
        { // Prefab eksik koşulunun gövdesi burada başlar.
            Debug.LogWarning($"{name}: Menzilli düşman için projectilePrefab atanmamış.", this); // Unity Console'a hangi düşmanda ayarın eksik olduğunu yazar.
            return; // Mermi oluşturmadan çıkar.
        } // Prefab eksik koşulunun gövdesi burada biter.

        Vector2 spawnPosition = projectileSpawnPoint != null ? projectileSpawnPoint.position : transform.position; // Mermi çıkış noktası yoksa düşman konumunu kullanır.
        Vector2 direction = ((Vector2)player.position - spawnPosition).normalized; // Mermiyi oyuncuya doğru yönlendirir.
        GameObject projectileObject = Instantiate(projectilePrefab, spawnPosition, Quaternion.identity); // Mermi prefab'ının sahne kopyasını oluşturur.
        EnemyProjectile projectile = projectileObject.GetComponent<EnemyProjectile>(); // Oluşan nesneden mermi davranış bileşenini alır.
        if (projectile != null) projectile.Initialize(direction, enemyData.attackDamage, obstacleLayer, transform); // Mermiye yön, hasar, duvar katmanı ve sahibini iletir.
        else Debug.LogWarning($"{name}: projectilePrefab üzerinde EnemyProjectile bileşeni bulunamadı.", projectileObject); // Prefab eksik bileşenle kurulmuşsa Console'a uyarı yazar.
    } // HandleAttack metodunun gövdesi burada biter.

    private void HandleFlee() // Düşük can durumunda oyuncudan uzağa hareket hedefi belirler.
    { // HandleFlee metodunun gövdesi burada başlar.
        Vector2 awayDirection = ((Vector2)transform.position - (Vector2)player.position).normalized; // Oyuncudan düşmana doğru kaçış yönünü hesaplar.
        if (awayDirection.sqrMagnitude < 0.001f) awayDirection = Vector2.up; // Konumlar aynıysa sıfır yön yerine yukarı yönü seçer.
        Vector2 fleeTarget = (Vector2)transform.position + awayDirection * fleeDistance; // Düşmanın mevcut konumundan uzağa kaçış hedefi oluşturur.
        SetMovementTarget(fleeTarget, enemyData.chaseSpeed); // Düşmanın chase hızıyla hedefinden uzaklaşmasını sağlar.
    } // HandleFlee metodunun gövdesi burada biter.

    private void SetMovementTarget(Vector2 target, float speed) // Fizik adımında kullanılacak hedef ve hızı ayarlar.
    { // SetMovementTarget metodunun gövdesi burada başlar.
        movementTarget = target; // Hedef konumu saklar.
        movementSpeed = speed; // Hareket hızını saklar.
        shouldMove = true; // FixedUpdate metoduna bu karede hareket etmesini bildirir.
    } // SetMovementTarget metodunun gövdesi burada biter.

    public void TakeDamage(int amount) // IDamageable arayüzünün istediği düşman hasar metodunu uygular.
    { // TakeDamage metodunun gövdesi burada başlar.
        if (amount <= 0 || isDead) return; // Geçersiz hasarı veya ölü düşmana gelen hasarı yok sayar.
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount); // Hasarı düşürür ve canın sıfır altına inmesini engeller.
        int maximumHealth = enemyData != null ? enemyData.maxHealth : 1; // Inspector verisi eksik olsa da log için güvenli maksimum can değeri belirler.
        Debug.Log($"{name} hasar aldı. Kalan can: {CurrentHealth}/{maximumHealth}.", this); // Düşmanın kalan canını Unity Console'a yazar.
        if (CurrentHealth > 0) return; // Can kaldıysa ölüm işlemlerine geçmez.
        isDead = true; // Ölüm işleminin ikinci kez tetiklenmesini engeller.
        shouldMove = false; // Ölen düşmanın fizik hareketini durdurur.
        Destroy(gameObject); // Temel örnekte canı sıfırlanan düşmanı sahneden kaldırır.
    } // TakeDamage metodunun gövdesi burada biter.

    private void OnDrawGizmos() // Scene görünümünde algılama, görüş ışını ve A* yolunu çizer.
    { // OnDrawGizmos metodunun gövdesi burada başlar.
        if (enemyData != null) // EnemyData bağlıysa görüş menzilini gösterir.
        { // EnemyData koşulunun gövdesi burada başlar.
            Gizmos.color = Color.yellow; // Algılama çemberi için sarı rengi seçer.
            Gizmos.DrawWireSphere(transform.position, enemyData.detectionRange); // Düşmanın algılama mesafesini çember olarak gösterir.
            Gizmos.color = Color.red; // Saldırı menzili için kırmızı rengi seçer.
            Gizmos.DrawWireSphere(transform.position, enemyData.attackRange); // Düşmanın saldırı mesafesini çember olarak gösterir.
        } // EnemyData koşulunun gövdesi burada biter.

        if (player != null) // Oyuncu atanmışsa görüş ışınını ve hedef çizgisini gösterir.
        { // Oyuncu koşulunun gövdesi burada başlar.
            Gizmos.color = CanSeePlayer() ? Color.green : Color.gray; // Görüş hattı açıksa yeşil, değilse gri renk seçer.
            Gizmos.DrawLine(transform.position, player.position); // Düşman ile oyuncu arasındaki görüş çizgisini çizer.
        } // Oyuncu koşulunun gövdesi burada biter.

        if (currentPath == null || currentPath.Count == 0) return; // Çizilecek A* yolu yoksa metottan çıkar.
        Gizmos.color = Color.cyan; // Yol çizgisi için camgöbeği rengini seçer.
        Vector3 previousPoint = transform.position; // Yol çiziminin başlangıcını düşmanın konumuna ayarlar.
        foreach (Vector2 point in currentPath) // Hesaplanan yol noktalarını sırasıyla gezer.
        { // foreach döngüsünün gövdesi burada başlar.
            Gizmos.DrawLine(previousPoint, point); // Önceki yol noktasıyla sıradaki noktayı birleştirir.
            Gizmos.DrawSphere(point, 0.06f); // Yol noktasını küçük küreyle görünür kılar.
            previousPoint = point; // Sonraki çizgi için önceki noktayı günceller.
        } // foreach döngüsünün gövdesi burada biter.
    } // OnDrawGizmos metodunun gövdesi burada biter.
} // EnemyAI sınıfının gövdesi burada biter.
