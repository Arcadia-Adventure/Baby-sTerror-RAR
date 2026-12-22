using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class NannyStateManager : MonoBehaviour
{
    const float DoorCheckInterval = 0.15f;
    const float DoorCheckRadius = 0.15f;
    const float LockedDoorIgnoreTime = 8f;
    const float MinJumpScareDistance = 0.8f;
    const int DoorBangAttackVariant = 0;
    const float RetreatRepathInterval = 0.4f;
    // Following a moving target: a new path when it has strayed this far from the current one, or this often.
    const float FollowRepathDistance = 0.5f;
    const float FollowRepathInterval = 0.25f;
    const float MinRetreatStep = 1f;
    const float RepelBlend = 0.2f;
    static readonly float[] RetreatAngles = { 0f, 45f, -45f, 90f, -90f };

    [Header("Components")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private NannyAnimationController animationController;
    [SerializeField] private NannyAudioController audioController;

    [Header("Movement")]
    [Tooltip("How fast she turns to face the direction she is moving, in degrees per second.")]
    [SerializeField] private float moveTurnSpeed = 720f;

    [Header("Patrol")]
    [Tooltip("Optional. Leave empty and she wanders to random reachable points around her spawn instead.")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float wanderRadius = 12f;
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float arriveTolerance = 0.8f;
    [Tooltip("Random pause at each patrol point, in seconds.")]
    [SerializeField] private Vector2 patrolPauseRange = new Vector2(1f, 3.5f);

    [Header("Detection")]
    [SerializeField] private float viewDistance = 12f;
    [SerializeField, Range(0f, 360f)] private float viewAngle = 110f;
    [Tooltip("She notices the player anywhere inside this radius, even directly behind her.")]
    [SerializeField] private float hearingRadius = 4f;
    [Tooltip("Height the sight check is cast from, in local units.")]
    [SerializeField] private float eyeHeight = 1.6f;
    [Tooltip("Geometry that blocks her line of sight. Hits on the player are ignored automatically.")]
    [SerializeField] private LayerMask sightBlockers = ~0;

    [Header("Noise")]
    [Tooltip("Extra hearing radius while the player carries the baby. Noise carries through walls, " +
             "but only tells her where to look.")]
    [SerializeField] private float babyNoiseBonus = 3f;
    [Tooltip("Extra hearing radius while the player is running.")]
    [SerializeField] private float sprintNoiseBonus = 3f;
    [Tooltip("Player speed above which they count as running. The player walks at 3.")]
    [SerializeField] private float sprintSpeedThreshold = 4f;

    [Header("Stealth")]
    [Tooltip("Hearing radius multiplier while the player crouches.")]
    [SerializeField, Range(0f, 1f)] private float crouchHearingMultiplier = 0.5f;
    [Tooltip("View distance multiplier while the player crouches.")]
    [SerializeField, Range(0f, 1f)] private float crouchViewMultiplier = 0.75f;
    [Tooltip("Baby-noise multiplier while the player crouches (they hush it).")]
    [SerializeField, Range(0f, 1f)] private float crouchBabyNoiseMultiplier = 0.5f;
    [Tooltip("A crouched player has to stay in view this long before she notices them.")]
    [SerializeField] private float crouchNoticeDelay = 0.35f;
    [Tooltip("View distance multiplier while the house power is out and the player's flashlight is off.")]
    [SerializeField, Range(0f, 1f)] private float darkViewMultiplier = 0.6f;
    [Tooltip("If she saw the player within this many seconds of them hiding, she knows where they are.")]
    [SerializeField] private float hideSawGrace = 0.5f;
    [Tooltip("How close she gets to a hiding spot before dragging the player out (it costs them one hit).")]
    [SerializeField] private float pullOutRange = 1.3f;
    [Tooltip("Seconds she stands looking at a hiding spot she wandered up to before moving on.")]
    [SerializeField] private float inspectTime = 3f;
    [Tooltip("Longest she follows a noise lure before giving up.")]
    [SerializeField] private float maxLureTime = 30f;
    [Tooltip("Hide in one spot longer than this and she finds you if she comes right up to it. " +
             "Stops a survive timer being waited out in a single wardrobe.")]
    [SerializeField] private float campTime = 25f;

    [Header("Chase")]
    [SerializeField] private float chaseSpeed = 4f;
    [SerializeField] private float searchSpeed = 2f;
    [Tooltip("How long she keeps hunting after losing sight of the player.")]
    [SerializeField] private float loseInterestTime = 6f;
    [Tooltip("Freeze and scream when she first spots the player.")]
    [SerializeField] private bool screamOnDetect = true;
    [Tooltip("Minimum time she stays frozen. She also waits until the scream animation has finished.")]
    [SerializeField] private float screamDuration = 1.2f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float attackDamage = 34f;
    [SerializeField] private float attackCooldown = 2.5f;
    [Tooltip("Delay from the swing starting to the moment damage lands, so the hit matches the animation.")]
    [SerializeField] private float attackImpactDelay = 0.45f;
    [Tooltip("She misses if the player escaped past this range by the time the hit lands.")]
    [SerializeField] private float attackHitRange = 2.4f;
    [SerializeField] private float attackTurnSpeed = 540f;

    [Header("Hunter")]
    [Tooltip("Hunter mode: seconds between drifts toward the player's area.")]
    [SerializeField] private float huntInterval = 15f;
    [Tooltip("Hunting destinations land this far around the player, so she closes in without homing.")]
    [SerializeField] private float huntRadius = 5f;

    [Header("Glimpse")]
    [Tooltip("Seconds the player has to look at her before she reacts.")]
    [SerializeField] private float glimpseNoticeTime = 0.4f;
    [Tooltip("She also reacts if the player walks this close, looking or not.")]
    [SerializeField] private float glimpseVanishDistance = 3f;
    [Tooltip("Half-angle around the camera's forward that counts as looking at her.")]
    [SerializeField] private float glimpseLookAngle = 25f;
    [SerializeField] private float glimpseTurnSpeed = 60f;

    [Header("Jump Scare")]
    [SerializeField] private float jumpScareDistance = 1.5f;
    [SerializeField] private float jumpScareLookDuration = 0.12f;
    [Tooltip("After a jump scare she can't attack for this long, so the player gets a chance to run.")]
    [SerializeField] private float jumpScareAttackGrace = 1.5f;

    [Header("Player Camera")]
    [Tooltip("What the player's camera turns to when she kills, jump-scares or is banished. " +
             "Drag in her head bone or an empty object on her face.")]
    [SerializeField] private Transform lookAtPoint;

    [Header("Doors")]
    [Tooltip("How far ahead she checks for a closed door in her way.")]
    [SerializeField] private float doorCheckDistance = 1f;
    [Tooltip("World height above her feet that the door check is cast from.")]
    [SerializeField] private float doorCheckHeight = 0.8f;
    [Tooltip("Seconds she pounds on a closed door before bursting through. Locked doors hold.")]
    [SerializeField] private float doorBreakTime = 2.5f;
    [SerializeField] private float doorBangInterval = 0.6f;
    [SerializeField] private LayerMask doorLayers = ~0;

    [Header("Player Attacks")]
    [Tooltip("Seconds she stays down after an axe hit.")]
    [SerializeField] private float knockdownDuration = 8f;
    [Tooltip("How fast she runs away from the extinguisher spray.")]
    [SerializeField] private float retreatSpeed = 3.5f;
    [Tooltip("How far away from the player each retreat step aims.")]
    [SerializeField] private float retreatDistance = 4f;
    [Tooltip("Longest a continuous extinguisher spray can push her back before she comes through it.")]
    [SerializeField] private float maxRepelTime = 4f;
    [Tooltip("After a push-back ends, the extinguisher can't push her again for this long.")]
    [SerializeField] private float repelImmunityTime = 3f;
    [Tooltip("Seconds she blends up off the floor.")]
    [SerializeField] private float getUpBlend = 0.4f;

    public NannyState State { get; private set; } = NannyState.Patrol;
    public NannyMode Mode => _mode;
    /// <summary>How long a jump scare holds the player, for anything that should wait for it to land.</summary>
    public float JumpScareDuration => screamDuration;

    /// <summary>The point on her the player's camera aims at to look her in the face.</summary>
    public Transform LookAtPoint => lookAtPoint != null ? lookAtPoint : transform;

    /// <summary>Middle of her body, standing or crawling. Her capsule only covers her legs, so weapons aim here.</summary>
    public Vector3 AimPoint => (transform.position + LookAtPoint.position) * 0.5f;

    /// <summary>Whether an axe hit or extinguisher spray can land on her right now.</summary>
    public bool CanBeHurt => isActiveAndEnabled && agent.isOnNavMesh && _mode != NannyMode.Glimpse
        && State is not (NannyState.Dead or NannyState.Banished or NannyState.KnockedDown);

    /// <summary>In the house and hunting: not hidden away, dead, banished or a harmless glimpse.</summary>
    public bool IsThreat => isActiveAndEnabled && !_harmless
        && _mode is NannyMode.Patrol or NannyMode.Hunter
        && State is not (NannyState.Dead or NannyState.Banished);

    Transform _player;
    PlayerController _playerController;
    PlayerHealth _playerHealth;
    Rigidbody _playerBody;
    PickDropController _pickDrop;
    Collider _bodyCollider;
    Vector3 _spawnPosition;
    Vector3 _lastKnownPlayerPosition;
    int _patrolIndex = -1;
    float _stateTimer;
    float _timeSinceSeenPlayer;
    float _patrolPauseDuration;
    float _screamEndTime;
    float _nextAttackTime;
    bool _attackPending;
    bool _hasPatrolTarget;
    bool _screamedThisHunt;
    bool _offNavMeshReported;

    NannyMode _mode = NannyMode.Patrol;
    bool _configured;
    bool _crawling;
    bool _harmless;
    bool _vanishing;
    float _glimpseLookTime;
    float _nextHuntTime;

    DoorController _door;
    Vector3 _doorPoint;
    DoorController _ignoredDoor;
    float _ignoreDoorUntil;
    float _nextDoorCheckTime;
    float _nextBangTime;
    NannyState _stateBeforeDoor;
    float _stateTimerBeforeDoor;

    float _repelStartTime;
    float _repelEndTime;
    float _repelImmuneUntil;
    float _nextRetreatTime;
    float _nextFollowRepathTime;

    // Stealth
    float _sightTimer;
    HideSpot _compromisedSpot;
    HideSpot _pullOutSpot;
    bool _pullOutPending;
    float _inspectUntil;

    // Noise lure
    bool _lured;
    float _lureLinger;
    float _lureArrivedAt = -1f;
    float _lureGiveUpAt;

    Vector3 EyePosition => transform.position + Vector3.up * eyeHeight * transform.lossyScale.y;
    Vector3 BodyCenter => _bodyCollider.enabled
        ? _bodyCollider.bounds.center
        : transform.position + Vector3.up;
    // The timer covers the frame before the animator picks up the Scream trigger.
    bool IsScreaming => Time.time < _screamEndTime || animationController.IsScreaming;
    bool IsRoaming => State is NannyState.Idle or NannyState.Patrol or NannyState.Chase or NannyState.Search;
    // Queries must use her agent type, or they can land on a NavMesh she can't stand on.
    NavMeshQueryFilter NavFilter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

    private void Awake()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (animationController == null) animationController = GetComponent<NannyAnimationController>();
        if (audioController == null) audioController = GetComponent<NannyAudioController>();
        _bodyCollider = GetComponent<Collider>();

        // Facing is driven from the actual velocity so she never slides sideways through turns.
        agent.updateRotation = false;

        _spawnPosition = transform.position;
    }

    private void Start()
    {
        // Once GamePlayManager has configured her, Activate decides where and how she starts.
        if (!_configured)
            EnterPatrol();
    }

    private void Update()
    {
        if (State == NannyState.Dead)
            return;

        if (!agent.isOnNavMesh)
        {
            if (!_offNavMeshReported)
                Debug.LogError($"[NannyStateManager] Not on the NavMesh at {transform.position}, so she can't move. " +
                               "Rebake the NavMesh Surface for her agent type, or move her spawn point onto it.", this);
            _offNavMeshReported = true;
            return;
        }
        _offNavMeshReported = false;

        ResolvePlayer();

        _stateTimer += Time.deltaTime;

        switch (State)
        {
            case NannyState.Idle:
            case NannyState.Patrol:
                TickPatrol();
                break;
            case NannyState.Chase:
                TickChase();
                break;
            case NannyState.Attack:
                TickAttack();
                break;
            case NannyState.Search:
                TickSearch();
                break;
            case NannyState.Glimpse:
                TickGlimpse();
                break;
            case NannyState.BangDoor:
                TickBangDoor();
                break;
            case NannyState.Banished:
                TickBanished();
                break;
            case NannyState.Repelled:
                TickRepelled();
                break;
            case NannyState.KnockedDown:
                TickKnockedDown();
                break;
            case NannyState.PullOut:
                TickPullOut();
                break;
        }

        // A tick can kill her or make her vanish.
        if (State == NannyState.Dead || !isActiveAndEnabled)
            return;

        if (IsRoaming && !IsScreaming)
        {
            CheckForBlockingDoor();
            FaceMovementDirection();
        }

        UpdateAnimationAndAudio();
    }

    /// <summary>Resolved on first use, since JumpScare can run before her first Update.</summary>
    void ResolvePlayer()
    {
        if (_player != null)
            return;

        PlayerController player = GamePlayManager.Instance.player;
        _player = player.transform;
        _playerController = player;
        _playerHealth = player.GetComponent<PlayerHealth>();
        _playerBody = player.GetComponent<Rigidbody>();
        // Looked up rather than via Instance, which would spawn an empty controller in test scenes.
        _pickDrop = FindFirstObjectByType<PickDropController>();
    }

    #region States

    void EnterPatrol()
    {
        State = NannyState.Patrol;
        _stateTimer = 0f;
        _patrolPauseDuration = 0f;
        _hasPatrolTarget = false;
        _screamedThisHunt = false;
        _lured = false;
        _inspectUntil = 0f;

        agent.speed = patrolSpeed;
        agent.isStopped = false;
    }

    void TickPatrol()
    {
        if (SpotsPlayer())
        {
            EnterChase();
            return;
        }

        if (TryCatchCamper())
            return;

        if (CanHearPlayer())
        {
            _lastKnownPlayerPosition = _player.position;
            EnterSearch();
            return;
        }

        if (TryStartHunt())
            return;

        if (_hasPatrolTarget)
        {
            if (!HasArrived())
                return;

            // Arrived: stand still for a beat before choosing the next point.
            _hasPatrolTarget = false;
            _stateTimer = 0f;
            _patrolPauseDuration = Random.Range(patrolPauseRange.x, patrolPauseRange.y);
            agent.isStopped = true;
            return;
        }

        if (_stateTimer < _patrolPauseDuration)
            return;

        if (TryPickPatrolDestination(out Vector3 destination))
        {
            agent.speed = patrolSpeed;
            agent.isStopped = false;
            agent.SetDestination(destination);
            _hasPatrolTarget = true;
        }

        _stateTimer = 0f;
    }

    /// <summary>Hunter mode: every so often, swap the patrol target for a spot near the player.</summary>
    bool TryStartHunt()
    {
        if (_mode != NannyMode.Hunter || Time.time < _nextHuntTime)
            return false;

        _nextHuntTime = Time.time + huntInterval;
        if (!TryFindPointNear(_player.position, huntRadius, out Vector3 destination))
            return false;

        agent.speed = Mathf.Max(patrolSpeed, searchSpeed);
        agent.isStopped = false;
        agent.SetDestination(destination);
        _hasPatrolTarget = true;
        _stateTimer = 0f;
        return true;
    }

    void EnterChase(bool forceScream = false)
    {
        bool scream = forceScream || (screamOnDetect && !_screamedThisHunt);

        State = NannyState.Chase;
        _stateTimer = 0f;
        _timeSinceSeenPlayer = 0f;
        _lured = false;
        _inspectUntil = 0f;
        agent.speed = chaseSpeed;
        agent.isStopped = false;

        if (scream)
        {
            _screamedThisHunt = true;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            PlayScream();
        }
    }

    void TickChase()
    {
        bool visible = CanSeePlayer();
        if (visible)
        {
            _lastKnownPlayerPosition = _player.position;
            _timeSinceSeenPlayer = 0f;
        }
        else
        {
            _timeSinceSeenPlayer += Time.deltaTime;
            if (CanHearPlayer())
                _lastKnownPlayerPosition = _player.position;
        }

        if (IsScreaming)
        {
            agent.isStopped = true;
            FacePlayer(attackTurnSpeed);
            return;
        }

        // She saw them hide: straight to the spot to drag them out, no giving up.
        if (_compromisedSpot != null)
        {
            if (HideSpot.Occupied != _compromisedSpot)
            {
                _compromisedSpot = null;
            }
            else
            {
                Vector3 spot = _compromisedSpot.ExitPosition;
                agent.isStopped = false;
                agent.speed = chaseSpeed;
                Follow(spot);

                Vector3 delta = spot - transform.position;
                delta.y = 0f;
                if (delta.magnitude <= pullOutRange)
                    EnterPullOut(_compromisedSpot);
                return;
            }
        }

        agent.isStopped = false;
        agent.speed = chaseSpeed;
        Follow(visible ? _player.position : _lastKnownPlayerPosition);

        if (visible && PlanarDistanceToPlayer() <= attackRange)
        {
            if (PlayerHoldsTalisman())
            {
                EnterBanished();
                return;
            }

            if (CanAttack())
            {
                EnterAttack();
                return;
            }
        }

        if (!visible && _timeSinceSeenPlayer >= loseInterestTime)
            EnterSearch();
    }

    void EnterAttack()
    {
        State = NannyState.Attack;
        _stateTimer = 0f;
        _attackPending = true;
        _nextAttackTime = Time.time + attackCooldown;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;

        int variant = animationController.AttackVariants[Random.Range(0, animationController.AttackVariants.Length)];

        animationController.PlayAttack(variant);
        audioController.PlayOneShot(NannySound.Attack);
    }

    void TickAttack()
    {
        FacePlayer(attackTurnSpeed);

        if (_attackPending && _stateTimer >= attackImpactDelay)
        {
            _attackPending = false;
            TryLandHit();
        }

        if (_stateTimer < attackCooldown)
            return;

        if (CanSeePlayer())
        {
            _lastKnownPlayerPosition = _player.position;
            EnterChase();
        }
        else if (_compromisedSpot != null)
        {
            // They dived into a hiding spot mid-swing; the chase goes straight to it.
            EnterChase();
        }
        else
        {
            EnterSearch();
        }
    }

    void TryLandHit()
    {
        if (_harmless || PlayerHoldsTalisman() || _playerController.IsHidden)
            return;

        if (_playerHealth.IsDead)
            return;

        if (PlanarDistanceToPlayer() > attackHitRange)
            return;

        _playerHealth.TakeDamage(attackDamage, LookAtPoint);
    }

    void EnterSearch()
    {
        State = NannyState.Search;
        _stateTimer = 0f;
        agent.speed = searchSpeed;
        agent.isStopped = false;
        agent.SetDestination(_lastKnownPlayerPosition);
    }

    void TickSearch()
    {
        if (SpotsPlayer())
        {
            _lastKnownPlayerPosition = _player.position;
            EnterChase();
            return;
        }

        if (TickInspectHidingSpot())
            return;

        if (_lured)
        {
            TickLure();
            return;
        }

        // Following a noise keeps the search alive for as long as the player keeps making it.
        if (CanHearPlayer())
        {
            _lastKnownPlayerPosition = _player.position;
            Follow(_lastKnownPlayerPosition);
            _stateTimer = 0f;
            return;
        }

        if (_stateTimer >= loseInterestTime || HasArrived())
            EnterPatrol();
    }

    void EnterGlimpse()
    {
        State = NannyState.Glimpse;
        _stateTimer = 0f;
        _glimpseLookTime = 0f;
        _vanishing = false;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    void TickGlimpse()
    {
        if (_vanishing)
        {
            if (!IsScreaming)
                Hide();
            return;
        }

        FacePlayer(glimpseTurnSpeed);

        if (IsPlayerLookingAtMe())
            _glimpseLookTime += Time.deltaTime;

        if (_glimpseLookTime >= glimpseNoticeTime || PlanarDistanceToPlayer() <= glimpseVanishDistance)
        {
            _vanishing = true;
            if (screamOnDetect)
                PlayScream();
        }
    }

    void EnterBangDoor(DoorController door, Vector3 contactPoint)
    {
        _stateBeforeDoor = State;
        _stateTimerBeforeDoor = _stateTimer;

        State = NannyState.BangDoor;
        _stateTimer = 0f;
        _door = door;
        _doorPoint = contactPoint;
        _nextBangTime = Time.time;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        animationController.PlayAttack(DoorBangAttackVariant);
    }

    void TickBangDoor()
    {
        // The player opened it for her, or something else did.
        if (_door.isDoorOpen)
        {
            ResumeAfterDoor();
            return;
        }

        FaceTowards(_doorPoint, attackTurnSpeed);

        if (Time.time >= _nextBangTime)
        {
            _door.BangOnDoor(audioController.DoorBangClip);
            _nextBangTime = Time.time + doorBangInterval;
        }

        if (_stateTimer < doorBreakTime)
            return;

        if (_door.isDoorLock)
        {
            // Locked doors hold, so she gives up on this one and goes elsewhere.
            _ignoredDoor = _door;
            _ignoreDoorUntil = Time.time + LockedDoorIgnoreTime;
            _door = null;
            EnterPatrol();
            return;
        }

        _door.ForceOpen();
        ResumeAfterDoor();
    }

    void ResumeAfterDoor()
    {
        _door = null;
        State = _stateBeforeDoor;
        _stateTimer = _stateTimerBeforeDoor;
        agent.isStopped = false;
        // The leaf is still swinging, so don't trip over the same door straight away.
        _nextDoorCheckTime = Time.time + 0.5f;
    }

    void EnterBanished()
    {
        State = NannyState.Banished;
        _stateTimer = 0f;
        _attackPending = false;
        _harmless = true;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;

        _playerController.ForceLookAt(LookAtPoint);
        PlayScream();
    }

    void TickBanished()
    {
        FacePlayer(attackTurnSpeed);

        if (IsScreaming || _stateTimer < screamDuration)
            return;

        Die();
        ObjectiveUIController.OnTaskEventReceived(TaskType.BanishNanny);
    }

    void EnterRepelled(float duration)
    {
        State = NannyState.Repelled;
        _stateTimer = 0f;
        _repelStartTime = Time.time;
        _repelEndTime = Time.time + duration;
        _nextRetreatTime = 0f;
        _attackPending = false;
        _door = null;
        _screamEndTime = 0f;

        agent.speed = retreatSpeed;
        // An attack or scream left playing would slide her across the floor in that pose.
        animationController.ReturnToLocomotion(RepelBlend);
        audioController.PlayOneShot(NannySound.Scream);
        UpdateRetreat();
    }

    void TickRepelled()
    {
        if (Time.time >= _repelEndTime)
        {
            _repelImmuneUntil = Time.time + repelImmunityTime;
            _lastKnownPlayerPosition = _player.position;
            _screamedThisHunt = true;
            EnterChase();
            return;
        }

        UpdateRetreat();

        // A closed door corners her rather than being banged down mid-retreat.
        if (TryFindBlockingDoor(out _, out _))
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        FaceMovementDirection();
    }

    /// <summary>
    /// Heads for a target that moves every frame. SetDestination is a full path search, so it
    /// only runs when the target leaves the current path's end or the path is a little old.
    /// </summary>
    void Follow(Vector3 target)
    {
        Vector3 offset = target - agent.destination;
        offset.y = 0f;
        if (Time.time < _nextFollowRepathTime && offset.sqrMagnitude < FollowRepathDistance * FollowRepathDistance)
            return;

        _nextFollowRepathTime = Time.time + FollowRepathInterval;
        agent.SetDestination(target);
    }

    void UpdateRetreat()
    {
        if (Time.time < _nextRetreatTime && !HasArrived())
            return;
        _nextRetreatTime = Time.time + RetreatRepathInterval;

        if (TryFindRetreatPoint(out Vector3 point))
        {
            agent.isStopped = false;
            agent.SetDestination(point);
        }
        else
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    void EnterKnockedDown()
    {
        State = NannyState.KnockedDown;
        _stateTimer = 0f;
        _attackPending = false;
        _door = null;
        _screamEndTime = 0f;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        SetBodyCollidersEnabled(false);

        animationController.SetSpeed(0f);
        animationController.PlayDeath();

        audioController.SetFootstepsActive(false);
        audioController.PlayOneShot(NannySound.Death);
    }

    void TickKnockedDown()
    {
        if (_stateTimer < knockdownDuration)
            return;

        SetBodyCollidersEnabled(true);
        _screamEndTime = Time.time + screamDuration;
        animationController.PlayGetUp(getUpBlend);
        audioController.PlayOneShot(NannySound.Scream);

        _lastKnownPlayerPosition = _player.position;
        _screamedThisHunt = true;
        EnterChase();
    }

    void PlayScream()
    {
        _screamEndTime = Time.time + screamDuration;
        animationController.PlayScream();
        audioController.PlayOneShot(NannySound.Scream);
    }

    void Hide()
    {
        _vanishing = false;
        audioController.SetFootstepsActive(false);
        audioController.Stop();
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Searching, she wandered up to the spot the player is hiding in without having seen them go
    /// in: she stops and stares at it for a moment (the tension beat), then moves on.
    /// </summary>
    /// <summary>
    /// The player has been sitting in one hiding spot too long and she's right next to it: she
    /// rips it open. Returns true if she found them.
    /// </summary>
    bool TryCatchCamper()
    {
        HideSpot spot = HideSpot.Occupied;
        if (spot == null || spot.Compromised || _harmless || spot.HiddenFor < campTime)
            return false;

        Vector3 offset = spot.ExitPosition - transform.position;
        if (Mathf.Abs(offset.y) > 1.5f || new Vector2(offset.x, offset.z).magnitude > 2.2f)
            return false;

        spot.Compromised = true;
        _compromisedSpot = spot;
        _lastKnownPlayerPosition = spot.ExitPosition;
        EnterChase(forceScream: true);
        return true;
    }

    bool TickInspectHidingSpot()
    {
        HideSpot spot = HideSpot.Occupied;
        if (TryCatchCamper())
            return true;
        if (spot == null || spot.Compromised)
        {
            if (_inspectUntil > 0f)
            {
                _inspectUntil = 0f;
                agent.isStopped = false;
            }
            return false;
        }

        if (_inspectUntil <= 0f)
        {
            Vector3 delta = spot.ExitPosition - transform.position;
            delta.y = 0f;
            if (delta.magnitude > 2.2f)
                return false;

            _inspectUntil = Time.time + inspectTime;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        FaceTowards(spot.transform.position, glimpseTurnSpeed * 2f);
        if (Time.time >= _inspectUntil)
            EnterPatrol();
        return true;
    }

    /// <summary>Following a noise lure: go there, look around for a while, then return to patrol.</summary>
    void TickLure()
    {
        if (Time.time >= _lureGiveUpAt)
        {
            EnterPatrol();
            return;
        }

        if (_lureArrivedAt < 0f)
        {
            if (!HasArrived())
                return;

            _lureArrivedAt = Time.time;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            return;
        }

        // Look around the spot the noise came from.
        transform.Rotate(0f, 45f * Time.deltaTime, 0f);
        if (Time.time - _lureArrivedAt >= _lureLinger)
            EnterPatrol();
    }

    void EnterPullOut(HideSpot spot)
    {
        State = NannyState.PullOut;
        _stateTimer = 0f;
        _pullOutSpot = spot;
        _pullOutPending = true;
        _compromisedSpot = null;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;

        animationController.PlayAttack(DoorBangAttackVariant);
        audioController.PlayOneShot(NannySound.Attack);
    }

    void TickPullOut()
    {
        FaceTowards(_pullOutSpot != null ? _pullOutSpot.transform.position : _player.position, attackTurnSpeed);

        if (_pullOutPending && _stateTimer >= attackImpactDelay)
        {
            _pullOutPending = false;
            if (_pullOutSpot != null && HideSpot.Occupied == _pullOutSpot)
            {
                _pullOutSpot.EjectPlayer();
                _playerController.ForceLookAt(LookAtPoint);
                if (!_harmless)
                    _playerHealth.TakeDamage(attackDamage, LookAtPoint, PlayerHealth.CausePulledFromHiding);
            }

            _pullOutSpot = null;
            _nextAttackTime = Time.time + attackCooldown;
        }

        if (_stateTimer < attackCooldown)
            return;

        _lastKnownPlayerPosition = _player.position;
        _screamedThisHunt = true;
        EnterChase();
    }

    #endregion

    #region Perception

    /// <summary>Hearing radius right now: a crouched player is quieter.</summary>
    float HearingRadiusNow => _playerController != null && _playerController.IsCrouched
        ? hearingRadius * crouchHearingMultiplier
        : hearingRadius;

    /// <summary>View distance right now: shorter for a crouched player, and in the dark unless their flashlight is on.</summary>
    float ViewDistanceNow
    {
        get
        {
            float distance = viewDistance;
            if (_playerController == null)
                return distance;

            if (_playerController.IsCrouched)
                distance *= crouchViewMultiplier;
            if (!HouseLights.IsPowerOn && !_playerController.IsFlashlightOn)
                distance *= darkViewMultiplier;
            return distance;
        }
    }

    /// <summary>
    /// Sight that turns into a chase. A crouched player has to stay in view for a moment first,
    /// so ducking behind cover just in time works.
    /// </summary>
    bool SpotsPlayer()
    {
        if (!CanSeePlayer())
        {
            _sightTimer = 0f;
            return false;
        }

        if (!_playerController.IsCrouched)
            return true;

        _sightTimer += Time.deltaTime;
        return _sightTimer >= crouchNoticeDelay;
    }

    bool CanSeePlayer()
    {
        if (_playerHealth.IsDead || _playerController.IsHidden)
            return false;

        Vector3 toPlayer = _player.position - transform.position;
        float distance = toPlayer.magnitude;

        bool withinEarshot = distance <= HearingRadiusNow;
        if (!withinEarshot)
        {
            if (distance > ViewDistanceNow)
                return false;

            Vector3 flatDirection = new Vector3(toPlayer.x, 0f, toPlayer.z);
            if (flatDirection.sqrMagnitude < 0.0001f)
                return false;

            if (Vector3.Angle(transform.forward, flatDirection.normalized) > viewAngle * 0.5f)
                return false;
        }

        return HasLineOfSight();
    }

    /// <summary>
    /// Noise reaches her through walls, unlike sight, so it only tells her where to go looking.
    /// </summary>
    bool CanHearPlayer()
    {
        if (_playerHealth.IsDead || _playerController.IsHidden)
            return false;

        float bonus = NoiseBonus();
        if (bonus <= 0f)
            return false;

        // Full distance, so the player on the floor above isn't heard as if they were next to her.
        return (_player.position - transform.position).magnitude <= HearingRadiusNow + bonus;
    }

    float NoiseBonus()
    {
        float bonus = 0f;
        if (_pickDrop.heldPickable is BabyController)
            bonus = _playerController.IsCrouched ? babyNoiseBonus * crouchBabyNoiseMultiplier : babyNoiseBonus;

        if (PlayerPlanarSpeed() > sprintSpeedThreshold)
            bonus = Mathf.Max(bonus, sprintNoiseBonus);

        return bonus;
    }

    bool HasLineOfSight()
    {
        Vector3 eye = EyePosition;
        // Aim just below the player's eyes. Their pivot is the capsule centre, so "pivot + 1m" was
        // above their head and crouching behind cover never broke her sight.
        Camera cam = _playerController != null ? _playerController.PlayerCamera : null;
        Vector3 target = cam != null ? cam.transform.position + Vector3.down * 0.1f : _player.position + Vector3.up * 0.5f;
        Vector3 direction = target - eye;

        if (!Physics.Raycast(eye, direction.normalized, out RaycastHit hit, direction.magnitude,
                sightBlockers, QueryTriggerInteraction.Ignore))
            return true;

        // The player's own capsule is the expected first hit, so it must not count as cover.
        return hit.transform.root == _player.root;
    }

    bool IsPlayerLookingAtMe()
    {
        Transform view = _playerController.PlayerCamera.transform;
        Vector3 toMe = BodyCenter - view.position;
        if (toMe.magnitude > viewDistance)
            return false;

        if (Vector3.Angle(view.forward, toMe) > glimpseLookAngle)
            return false;

        return HasLineOfSight();
    }

    bool PlayerHoldsTalisman()
    {
        // Cached once in ResolvePlayer; look again if that missed, rather than throw every frame
        // of a chase and leave her stuck beside the player.
        if (_pickDrop == null)
            _pickDrop = FindFirstObjectByType<PickDropController>();
        PickableItem held = _pickDrop != null ? _pickDrop.heldPickable : null;
        return held != null && held.itemType == ItemType.Talisman;
    }

    float PlayerPlanarSpeed()
    {
        Vector3 velocity = _playerBody.linearVelocity;
        velocity.y = 0f;
        return velocity.magnitude;
    }

    float PlanarDistanceToPlayer()
    {
        Vector3 delta = _player.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    void CheckForBlockingDoor()
    {
        if (Time.time < _nextDoorCheckTime)
            return;
        _nextDoorCheckTime = Time.time + DoorCheckInterval;

        if (!TryFindBlockingDoor(out DoorController door, out Vector3 contactPoint))
            return;

        if (door == _ignoredDoor && Time.time < _ignoreDoorUntil)
            return;

        EnterBangDoor(door, contactPoint);
    }

    /// <summary>
    /// The NavMesh is baked straight through the doorways, so a closed door has to be spotted
    /// physically or she would walk through it.
    /// </summary>
    bool TryFindBlockingDoor(out DoorController door, out Vector3 contactPoint)
    {
        door = null;
        contactPoint = default;

        if (agent.isStopped || !agent.hasPath)
            return false;

        Vector3 direction = agent.steeringTarget - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return false;

        Vector3 origin = transform.position + Vector3.up * doorCheckHeight;
        if (!Physics.SphereCast(origin, DoorCheckRadius, direction.normalized, out RaycastHit hit,
                doorCheckDistance, doorLayers, QueryTriggerInteraction.Ignore))
            return false;

        door = hit.collider.GetComponentInParent<DoorController>();
        if (door == null || door.isDoorOpen)
            return false;

        contactPoint = hit.point;
        return true;
    }

    #endregion

    #region Helpers

    bool CanAttack() => !_harmless && Time.time >= _nextAttackTime;

    void SetBodyCollidersEnabled(bool enabled)
    {
        foreach (Collider body in GetComponents<Collider>())
            body.enabled = enabled;
    }

    bool HasArrived()
    {
        if (agent.pathPending)
            return false;

        return agent.remainingDistance <= Mathf.Max(arriveTolerance, agent.stoppingDistance);
    }

    bool TryPickPatrolDestination(out Vector3 destination)
    {
        if (patrolPoints.Length > 0)
        {
            _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
            destination = patrolPoints[_patrolIndex].position;
            return true;
        }

        return TryFindPointNear(_spawnPosition, wanderRadius, out destination);
    }

    bool TryFindPointNear(Vector3 center, float radius, out Vector3 destination)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, radius, NavFilter))
            {
                destination = hit.position;
                return true;
            }
        }

        destination = transform.position;
        return false;
    }

    /// <summary>
    /// A clear spot right in front of the player, or right behind them if they are facing a wall,
    /// so the forced look turns them around into her.
    /// </summary>
    bool TryFindJumpScareSpot(Vector3 forward, out Vector3 spot)
    {
        spot = default;
        if (!NavMesh.SamplePosition(_player.position, out NavMeshHit start, 2f, NavFilter))
            return false;

        for (int side = 0; side < 2; side++)
        {
            Vector3 direction = side == 0 ? forward : -forward;
            Vector3 target = start.position + direction * jumpScareDistance;
            Vector3 end = NavMesh.Raycast(start.position, target, out NavMeshHit blocked, NavFilter)
                ? blocked.position
                : target;

            if ((end - start.position).magnitude >= MinJumpScareDistance)
            {
                spot = end;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A reachable spot away from the player, veering to the side when a wall is straight behind her.
    /// </summary>
    bool TryFindRetreatPoint(out Vector3 point)
    {
        Vector3 away = transform.position - _player.position;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward;

        foreach (float angle in RetreatAngles)
        {
            Vector3 target = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * away * retreatDistance;
            Vector3 end = NavMesh.Raycast(transform.position, target, out NavMeshHit blocked, NavFilter)
                ? blocked.position
                : target;

            if ((end - transform.position).magnitude >= MinRetreatStep)
            {
                point = end;
                return true;
            }
        }

        point = transform.position;
        return false;
    }

    void PlaceAt(Vector3 position, Quaternion rotation)
    {
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavFilter))
            agent.Warp(hit.position);
        else
            Debug.LogError($"[NannyStateManager] No NavMesh for her agent type within 2m of {position}, so she can't be placed there.", this);

        Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(forward.normalized);
    }

    void FacePlayer(float turnSpeed) => FaceTowards(_player.position, turnSpeed);

    void FaceTowards(Vector3 point, float turnSpeed)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(direction.normalized),
            turnSpeed * Time.deltaTime);
    }

    void FaceMovementDirection()
    {
        Vector3 velocity = PlanarVelocity();
        if (velocity.sqrMagnitude < 0.01f)
            return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(velocity.normalized),
            moveTurnSpeed * Time.deltaTime);
    }

    Vector3 PlanarVelocity()
    {
        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        return velocity;
    }

    void UpdateAnimationAndAudio()
    {
        // Always the real velocity: after isStopped the agent still brakes, and the legs must follow.
        float speed = PlanarVelocity().magnitude;
        animationController.SetSpeed(speed);
        audioController.SetFootstepsActive(speed > 0.2f);

        // One-shots (attack, scream, death) always finish first; the controller holds the loop back until then.
        audioController.SetLoop(VoiceLoopForState());
    }

    NannySound VoiceLoopForState() => State switch
    {
        NannyState.Chase or NannyState.BangDoor => NannySound.Chasing,
        // Her attack clip is the only voice here: the chase growl must not fill the rest of the swing.
        NannyState.Attack or NannyState.PullOut => NannySound.None,
        // Leave the death groan, or the shriek at the spray, alone.
        NannyState.KnockedDown or NannyState.Repelled => NannySound.None,
        _ => NannySound.Breathing,
    };

    #endregion

    #region Public API

    /// <summary>Applies a level's tuning. She stays where she is until Activate.</summary>
    /// <summary>
    /// Multiplies her patrol and chase speeds from the level's setup and any retunes, e.g. below 1
    /// when the player keeps failing a night. Set it before the level runner configures her.
    /// </summary>
    public float SpeedScale { get; set; } = 1f;

    public void Configure(NannyModule setup, Transform[] route)
    {
        _configured = true;
        patrolPoints = route;

        _mode = setup.mode;
        patrolSpeed = setup.patrolSpeed * SpeedScale;
        chaseSpeed = setup.chaseSpeed * SpeedScale;
        viewDistance = setup.viewDistance;
        viewAngle = setup.viewAngle;
        hearingRadius = setup.hearingRadius;
        babyNoiseBonus = setup.babyNoiseBonus;
        attackDamage = setup.attackDamage;
        loseInterestTime = setup.loseInterestTime;
        huntInterval = setup.huntInterval;
        doorBreakTime = setup.doorBreakTime;
        _crawling = setup.crawling;
    }

    /// <summary>Brings her into the level at the spawn point and starts her mode's behaviour.</summary>
    public void Activate(Transform spawnPoint)
    {
        if (State == NannyState.Dead)
            return;

        gameObject.SetActive(true);

        if (spawnPoint != null)
            PlaceAt(spawnPoint.position, spawnPoint.rotation);
        else
            Debug.LogWarning("[NannyStateManager] No spawn point for this level, so she starts where she stands.", this);

        _spawnPosition = transform.position;
        _patrolIndex = -1;
        // The first hunt comes sooner, so a Hunter level gets going quickly.
        _nextHuntTime = Time.time + huntInterval * 0.5f;
        SetCrawling(_crawling);

        if (_mode == NannyMode.Glimpse)
            EnterGlimpse();
        else
            EnterPatrol();
    }

    /// <summary>
    /// Appears in the player's face, screams, and forces their view onto her. In Glimpse mode she
    /// vanishes afterwards; otherwise the chase starts from there.
    /// </summary>
    public void JumpScare(PlayerController player)
    {
        if (State == NannyState.Dead)
            return;

        gameObject.SetActive(true);
        ResolvePlayer();

        // She can't appear in the face of someone inside a wardrobe: drag them out first.
        if (player.IsHidden && player.CurrentHideSpot != null)
            player.CurrentHideSpot.EjectPlayer();

        Transform view = player.PlayerCamera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = player.transform.forward;
        forward.Normalize();

        if (!TryFindJumpScareSpot(forward, out Vector3 spot))
        {
            Debug.LogError($"[NannyStateManager] Jump scare skipped: no NavMesh for her agent type near the player at {player.transform.position}.", this);
            return;
        }

        if (State == NannyState.KnockedDown)
            SetBodyCollidersEnabled(true);

        Vector3 toPlayer = player.transform.position - spot;
        PlaceAt(spot, Quaternion.LookRotation(toPlayer.sqrMagnitude > 0.0001f ? toPlayer : -forward));
        SetCrawling(_crawling);

        _nextAttackTime = Mathf.Max(_nextAttackTime, Time.time + jumpScareAttackGrace);
        player.ForceLookAt(LookAtPoint, jumpScareLookDuration);

        if (_mode == NannyMode.Glimpse)
        {
            EnterGlimpse();
            _vanishing = true;
            PlayScream();
        }
        else
        {
            _lastKnownPlayerPosition = player.transform.position;
            EnterChase(forceScream: true);
        }
    }

    /// <summary>Makes her harmless for good, e.g. once the level is won. A running scare still plays out.</summary>
    public void StandDown()
    {
        _harmless = true;
        _attackPending = false;
    }

    /// <summary>Stops the hunt for good and plays the death animation.</summary>
    public void Die()
    {
        if (State == NannyState.Dead)
            return;

        State = NannyState.Dead;
        _attackPending = false;
        _harmless = true;
        _door = null;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        agent.enabled = false;

        // The upright capsule would leave an invisible wall where her body has fallen.
        SetBodyCollidersEnabled(false);

        animationController.SetSpeed(0f);
        animationController.PlayDeath();

        audioController.SetFootstepsActive(false);
        audioController.PlayOneShot(NannySound.Death);
    }

    /// <summary>Sends her hunting toward a position, e.g. from a scripted scare or a noise.</summary>
    public void AlertTo(Vector3 position)
    {
        if (State is NannyState.Dead or NannyState.KnockedDown || _mode == NannyMode.Glimpse)
            return;

        _lastKnownPlayerPosition = position;
        EnterChase();
    }

    /// <summary>An axe blow: she drops on the spot and gets back up after knockdownDuration.</summary>
    public void KnockDown()
    {
        if (CanBeHurt)
            EnterKnockedDown();
    }

    /// <summary>
    /// Extinguisher spray, called every frame it reaches her. She runs away from the player until
    /// holdTime after the last call, but never longer than maxRepelTime in one go, so a constant
    /// spray can't hold her off forever.
    /// </summary>
    public void Repel(float holdTime)
    {
        if (!CanBeHurt || Time.time < _repelImmuneUntil)
            return;

        ResolvePlayer();
        if (State != NannyState.Repelled)
        {
            EnterRepelled(Mathf.Min(holdTime, maxRepelTime));
            return;
        }

        float cap = _repelStartTime + maxRepelTime;
        _repelEndTime = Mathf.Max(_repelEndTime, Mathf.Min(Time.time + holdTime, cap));
    }

    public void SetCrawling(bool isCrawling)
    {
        _crawling = isCrawling;
        animationController.SetCrawling(isCrawling);
    }

    /// <summary>
    /// Changes her tuning mid-level, e.g. Patrol to Hunter after a task or as a survive timer runs
    /// down. Only the groups switched on in the retune change. Safe whether she's active or not.
    /// </summary>
    public void Retune(NannyRetune retune)
    {
        if (retune == null)
            return;

        if (retune.changeSpeeds)
        {
            patrolSpeed = retune.patrolSpeed * SpeedScale;
            chaseSpeed = retune.chaseSpeed * SpeedScale;
        }

        if (retune.changeSenses)
        {
            viewDistance = retune.viewDistance;
            viewAngle = retune.viewAngle;
            hearingRadius = retune.hearingRadius;
            babyNoiseBonus = retune.babyNoiseBonus;
            loseInterestTime = retune.loseInterestTime;
        }

        if (retune.changeThreat)
        {
            attackDamage = retune.attackDamage;
            huntInterval = retune.huntInterval;
            if (_mode == NannyMode.Hunter)
                _nextHuntTime = Mathf.Min(_nextHuntTime, Time.time + huntInterval * 0.5f);
        }

        if (retune.changeCrawling && isActiveAndEnabled)
            SetCrawling(retune.crawling);
        else if (retune.changeCrawling)
            _crawling = retune.crawling;

        if (retune.changeMode && retune.mode != _mode)
            SwitchMode(retune.mode);

        if (isActiveAndEnabled && agent.isOnNavMesh)
            RefreshAgentSpeed();
    }

    void SwitchMode(NannyMode mode)
    {
        NannyMode previous = _mode;
        _mode = mode;

        // Not in the level yet: Activate starts her in the new mode.
        if (!isActiveAndEnabled || State == NannyState.Dead)
            return;

        switch (mode)
        {
            case NannyMode.None:
                Hide();
                break;

            case NannyMode.Glimpse:
                if (IsRoaming)
                    EnterGlimpse();
                break;

            default:
                if (previous == NannyMode.Glimpse && State == NannyState.Glimpse)
                {
                    _vanishing = false;
                    EnterPatrol();
                }

                // A new hunter starts drifting toward the player soon.
                if (mode == NannyMode.Hunter)
                    _nextHuntTime = Time.time + 1f;
                break;
        }
    }

    void RefreshAgentSpeed()
    {
        switch (State)
        {
            case NannyState.Idle:
            case NannyState.Patrol:
                agent.speed = patrolSpeed;
                break;
            case NannyState.Chase:
                agent.speed = chaseSpeed;
                break;
            case NannyState.Search:
                agent.speed = searchSpeed;
                break;
        }
    }

    /// <summary>
    /// A noise elsewhere in the house (a ringing phone, the TV): she goes to look and lingers there.
    /// Returns false if she's too busy to take the bait, e.g. chasing someone she can see.
    /// </summary>
    public bool Investigate(Vector3 position, float linger)
    {
        if (!isActiveAndEnabled || !agent.isOnNavMesh || _mode is NannyMode.None or NannyMode.Glimpse)
            return false;

        if (State is NannyState.Dead or NannyState.KnockedDown or NannyState.Banished or NannyState.Repelled
            or NannyState.Attack or NannyState.PullOut or NannyState.Glimpse)
            return false;

        ResolvePlayer();
        if (State == NannyState.Chase && _timeSinceSeenPlayer < 1f)
            return false;

        if (State == NannyState.BangDoor)
        {
            _door = null;
            agent.isStopped = false;
        }

        _lastKnownPlayerPosition = NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavFilter)
            ? hit.position
            : position;

        _lured = true;
        _lureLinger = Mathf.Max(0f, linger);
        _lureArrivedAt = -1f;
        _lureGiveUpAt = Time.time + maxLureTime;
        _inspectUntil = 0f;
        EnterSearch();
        return true;
    }

    /// <summary>The player just climbed into a hiding spot. Did she see them do it?</summary>
    public void OnPlayerHid(HideSpot spot)
    {
        if (spot == null || !isActiveAndEnabled || _harmless)
            return;

        ResolvePlayer();
        bool sawIt = State == NannyState.Attack
            || (State == NannyState.Chase && _timeSinceSeenPlayer <= hideSawGrace
                && Vector3.Distance(transform.position, spot.ExitPosition) <= viewDistance);

        if (!sawIt)
            return;

        spot.Compromised = true;
        _compromisedSpot = spot;
        _lastKnownPlayerPosition = spot.ExitPosition;

        if (State == NannyState.Attack)
        {
            // Mid-swing: let the swing finish (it misses), then come for the spot.
            _attackPending = false;
        }
    }

    public void OnPlayerLeftHiding(HideSpot spot)
    {
        if (_compromisedSpot == spot)
            _compromisedSpot = null;

        if (_inspectUntil > 0f)
        {
            _inspectUntil = 0f;
            if (agent.isOnNavMesh)
                agent.isStopped = false;
        }
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight * transform.lossyScale.y;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(eye, viewDistance);
        Quaternion left = Quaternion.AngleAxis(-viewAngle * 0.5f, Vector3.up);
        Quaternion right = Quaternion.AngleAxis(viewAngle * 0.5f, Vector3.up);
        Gizmos.DrawRay(eye, left * transform.forward * viewDistance);
        Gizmos.DrawRay(eye, right * transform.forward * viewDistance);

        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, hearingRadius);

        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, hearingRadius + Mathf.Max(babyNoiseBonus, sprintNoiseBonus));

        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
