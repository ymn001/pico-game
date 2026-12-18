using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace HomecomingVR
{
    /// <summary>Editor-playable, headset-first narrative. All world changes follow the player's actions.</summary>
    public sealed class HomecomingDirector : MonoBehaviour
    {
        public enum ExperienceStage { Classroom, CardFound, Corridor, CardAccepted, Conversation, Afterglow, Ended }
        [Serializable] public sealed class DialogueLine
        {
            public string speaker;
            public string text;
            public string file;
            public float pauseAfter = 3f;
            public float duration = 5f;
        }
        [Serializable] public sealed class DialogueScript { public DialogueLine[] lines; }

        [Header("Player — original Starter Assets XR Origin")]
        public Camera head;
        public Transform xrOrigin;
        public TMP_FontAsset font;
        [Header("Narrative objects")]
        public HomecomingObservation[] observations;
        public XRGrabInteractable card;
        public XRGrabInteractable handset;
        public Transform cardReader;
        public Transform cradle;
        public Transform corridorEntry;
        public Transform phonePoint;
        public TextMeshPro[] wallTexts;
        public TextMeshPro subtitle;
        public Renderer readerIndicator;
        public Light phoneLight;
        [Header("Audio")]
        public AudioClip ambientClip, sniffClip, dialClip, hangupClip, pickupClip;
        public AudioClip[] dialogueClips;
        public TextAsset dialogueScript;
        [Header("Prebuilt scene systems — nothing is instantiated during Play")]
        public AudioSource roomAudio, bodyAudio, phoneAudio;
        public CanvasGroup fadeGroup;
        public Transform desktopHold;
        public ExperienceStage entryStage = ExperienceStage.Classroom;
        public string nextSceneName;
        [Header("Pacing / comfort")]
        public float quietIntroSeconds = 30f;
        public float dialoguePace = 1f;
        public float contemplationSeconds = 8f;
        public bool desktopPreview = true;
        [Tooltip("Card must physically approach this close to the reader while being held.")]
        public float swipeDistance = .18f;
        public ExperienceStage stage;

        public bool CardTaken { get; private set; }
        public bool CardAuthorized { get; private set; }
        public bool PhoneConnected { get; private set; }
        public bool CallComplete { get; private set; }
        public bool Ended { get; private set; }
        public bool IntroComplete => elapsed >= quietIntroSeconds;
        public int ObservedCount { get; private set; }
        public float Elapsed => elapsed;

        DialogueLine[] lines;
        Coroutine callRoutine, endingRoutine;
        readonly bool[] observed = new bool[3];
        Vector3 cardStart, handsetStart;
        Quaternion cardRotation, handsetRotation;
        XRGrabInteractable desktopHeld;
        float elapsed, lastMessageUntil, hintAt = 68f, releaseAt = -1f, cardDroppedAt = -1f;
        float desktopYaw, desktopPitch;
        float[] wordOpacity;
        int wordTarget;
        int callGeneration;
        bool sniffed, corridorReached, initialHintShown, transitioning, needsFadeIn;
        ContinuousMoveProvider[] moveProviders;
        bool[] moveWasEnabled;
        TeleportationProvider[] teleportProviders;
        bool[] teleportWasEnabled;
        BaseTeleportationInteractable[] teleportTargets;
        bool[] targetWasEnabled;
        bool movementLocked;

        void Awake()
        {
            if (head == null) head = Camera.main;
            if (xrOrigin == null && head != null) xrOrigin = head.transform.root;
            if (font == null && subtitle != null) font = subtitle.font;
            if (card != null) { cardStart = card.transform.position; cardRotation = card.transform.rotation; }
            if (handset != null) { handsetStart = handset.transform.position; handsetRotation = handset.transform.rotation; }
            if (observations != null) foreach (var point in observations) if (point != null) point.director = this;
            if (wallTexts == null) wallTexts = Array.Empty<TextMeshPro>();
            wordOpacity = new float[wallTexts.Length];
            foreach (var word in wallTexts)
            {
                if (word == null) continue;
                Color color = word.color; color.a = 0; word.color = color;
            }
            if (subtitle != null) { subtitle.text = ""; if (font != null) subtitle.font = font; }
            stage = entryStage;
            CardTaken = entryStage >= ExperienceStage.CardFound;
            CardAuthorized = entryStage >= ExperienceStage.CardAccepted;
            needsFadeIn = HomecomingSession.transferPending;
            if (HomecomingSession.transferPending)
            {
                CardTaken = HomecomingSession.cardTaken;
                CardAuthorized = HomecomingSession.cardAuthorized;
                wordTarget = Mathf.Clamp(HomecomingSession.wallWordCount, 0, wallTexts.Length);
                for (int i = 0; i < observed.Length; i++)
                {
                    observed[i] = (HomecomingSession.observationsMask & (1 << i)) != 0;
                    if (observed[i]) ObservedCount++;
                }
                HomecomingSession.transferPending = false;
            }
            if (entryStage != ExperienceStage.Classroom)
            {
                elapsed = quietIntroSeconds;
                initialHintShown = true;
                // Each independent chapter has a useful starting state; arriving from a previous
                // chapter preserves every mark the player has already seen.
                wordTarget = Mathf.Max(wordTarget, Mathf.Min(entryStage >= ExperienceStage.Corridor ? 12 : 4, wallTexts.Length));
            }
            if (!CardTaken) LockVirtualTranslation();
            if (roomAudio != null && ambientClip != null) { roomAudio.clip = ambientClip; roomAudio.loop = true; roomAudio.Play(); }
            LoadDialogue();
            if (fadeGroup != null) { fadeGroup.alpha = needsFadeIn ? 1 : 0; fadeGroup.blocksRaycasts = false; }
            if (head != null)
            {
                desktopYaw = xrOrigin != null ? xrOrigin.eulerAngles.y : 0;
            }
            Application.runInBackground = true;
        }

        IEnumerator Start()
        {
            if (!needsFadeIn || fadeGroup == null) yield break;
            for (float time = 0; time < .9f; time += Time.deltaTime)
            {
                fadeGroup.alpha = 1f - Mathf.SmoothStep(0, 1, time / .9f);
                yield return null;
            }
            fadeGroup.alpha = 0;
        }

        void OnEnable()
        {
            if (card != null) card.selectEntered.AddListener(CardGrabbed);
            if (handset != null)
            {
                handset.selectEntered.AddListener(HandsetGrabbed);
                handset.selectExited.AddListener(HandsetReleased);
            }
        }

        void OnDisable()
        {
            if (card != null) card.selectEntered.RemoveListener(CardGrabbed);
            if (handset != null)
            {
                handset.selectEntered.RemoveListener(HandsetGrabbed);
                handset.selectExited.RemoveListener(HandsetReleased);
            }
        }

        void CardGrabbed(SelectEnterEventArgs _) { TakeCard(); }
        void HandsetGrabbed(SelectEnterEventArgs _) { releaseAt = -1; LiftHandset(); }
        void HandsetReleased(SelectExitEventArgs _) { releaseAt = Time.time; }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (Ended || transitioning) return;
            if (subtitle != null && Time.time >= lastMessageUntil && subtitle.text.Length > 0) subtitle.text = "";
            if (IntroComplete && !initialHintShown)
            {
                initialHintShown = true;
                Say("放学很久了。", 4.5f);
            }
            if (!sniffed && elapsed > quietIntroSeconds + 52f)
            {
                sniffed = true;
                if (sniffClip != null && bodyAudio != null) bodyAudio.PlayOneShot(sniffClip, .65f);
            }
            if (elapsed > hintAt && !PhoneConnected && !CallComplete)
            {
                hintAt = elapsed + 55f;
                if (!CardTaken && ObservedCount > 0) Say("书页之间，露出校园卡的一角。", 4.5f);
                else if (CardTaken && !CardAuthorized) Say("走廊尽头，公用电话的灯还亮着。", 5f);
                else if (CardAuthorized) Say("可以拿起听筒了。", 4f);
            }
            if (CardTaken && !corridorReached && corridorEntry != null && head != null)
            {
                var delta = head.transform.position - corridorEntry.position; delta.y = 0;
                if (delta.magnitude < 2.3f)
                {
                    corridorReached = true; stage = ExperienceStage.Corridor;
                    wordTarget = Mathf.Max(wordTarget, Mathf.Min(12, wallTexts.Length));
                }
            }
            bool cardHeld = card != null && (card.isSelected || desktopHeld == card);
            if (cardHeld && cardReader != null && Vector3.Distance(card.transform.position, cardReader.position) < swipeDistance) SwipeCard();
            if (handset != null && releaseAt > 0 && !handset.isSelected && desktopHeld != handset)
            {
                float age = Time.time - releaseAt;
                float distance = cradle != null ? Vector3.Distance(handset.transform.position, cradle.position) : 100f;
                if ((age > .32f && distance < .32f) || age > 3.8f || handset.transform.position.y < -.2f)
                {
                    releaseAt = -1;
                    ReturnHandset();
                }
            }
            RecoverDropped(card, cardStart, cardRotation);
            if (handset != null && !handset.isSelected && desktopHeld != handset && handset.transform.position.y < -1f)
                ReturnHandset();
            UpdateWords();
        }

        void LateUpdate()
        {
            // Every desktop path is suppressed whenever a device is tracking, preserving HMD pose authority.
            if (desktopPreview && !XRSettings.isDeviceActive && !transitioning) UpdateDesktop();
        }

        public void Observe(HomecomingObservation.Kind kind)
        {
            if (!IntroComplete || CallComplete) return;
            int index = (int)kind;
            if (index < 0 || index >= observed.Length) return;
            if (!observed[index]) { observed[index] = true; ObservedCount++; }
            string message = kind == HomecomingObservation.Kind.Exam ? "红笔又停在同一道题上。" :
                kind == HomecomingObservation.Kind.Notebook ? "写了又改，还是没有翻到下一页。" : "校医室的纸条，还压在瓶子下面。";
            if (observations != null) foreach (var point in observations)
                if (point != null && point.kind == kind && !string.IsNullOrWhiteSpace(point.revealText)) message = point.revealText;
            Say(message, 5f);
            if (kind == HomecomingObservation.Kind.Medicine && sniffClip != null && bodyAudio != null)
            {
                bodyAudio.PlayOneShot(sniffClip, .45f);
                StartCoroutine(DuckRoom());
            }
        }

        IEnumerator DuckRoom()
        {
            if (roomAudio == null) yield break;
            float volume = roomAudio.volume; roomAudio.volume = volume * .22f;
            yield return new WaitForSeconds(1.3f);
            roomAudio.volume = volume;
        }

        public void TakeCard()
        {
            if (CardTaken || Ended) return;
            CardTaken = true;
            RestoreVirtualTranslation();
            stage = ExperienceStage.CardFound;
            wordTarget = Mathf.Min(4, wallTexts.Length);
            if (pickupClip != null && bodyAudio != null) bodyAudio.PlayOneShot(pickupClip, .6f);
            PulseHands(.18f, .07f);
            if (IntroComplete) Say("校园卡。走廊的电话还可以用。", 5f);
        }

        public void SwipeCard()
        {
            if (!CardTaken || CardAuthorized || CallComplete) return;
            CardAuthorized = true; stage = ExperienceStage.CardAccepted;
            if (pickupClip != null && phoneAudio != null) phoneAudio.PlayOneShot(pickupClip, .75f);
            if (readerIndicator != null)
            {
                var block = new MaterialPropertyBlock(); readerIndicator.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(.22f, .72f, .45f));
                block.SetColor("_EmissionColor", new Color(.12f, .48f, .23f));
                readerIndicator.SetPropertyBlock(block);
            }
            if (phoneLight != null) phoneLight.intensity *= 1.16f;
            PulseHands(.22f, .08f);
            Say("滴。\n拿起听筒。", 4f);
            if (handset != null && (handset.isSelected || desktopHeld == handset)) LiftHandset();
        }

        public void LiftHandset()
        {
            if (PhoneConnected || CallComplete || Ended) return;
            if (!CardAuthorized)
            {
                Say(CardTaken ? "先把校园卡靠近刷卡区。" : "电话旁有一个校园卡刷卡口。", 4.5f);
                return;
            }
            PhoneConnected = true; stage = ExperienceStage.Conversation;
            callRoutine = StartCoroutine(Conversation(++callGeneration));
        }

        IEnumerator Conversation(int generation)
        {
            if (dialClip != null && phoneAudio != null) phoneAudio.PlayOneShot(dialClip, .65f);
            Say("嘟——", 3f);
            yield return new WaitForSeconds(3.7f * Mathf.Max(.01f, dialoguePace));
            for (int i = 0; i < lines.Length; i++)
            {
                if (generation != callGeneration || CallComplete || Ended) yield break;
                var line = lines[i];
                AudioClip voice = dialogueClips != null && i < dialogueClips.Length ? dialogueClips[i] : null;
                float speechLength = voice != null ? voice.length : Mathf.Max(2.5f, line.duration);
                if (voice != null && phoneAudio != null) phoneAudio.PlayOneShot(voice, line.speaker == "我" ? .62f : .92f);
                Say((string.IsNullOrEmpty(line.speaker) ? "" : line.speaker + "：") + line.text,
                    Mathf.Max(2.5f, speechLength + 1.2f) * Mathf.Max(.01f, dialoguePace));
                wordTarget = Mathf.RoundToInt(Mathf.Lerp(Mathf.Min(14, wallTexts.Length), wallTexts.Length, (i + 1f) / lines.Length));
                float duration = Mathf.Max(speechLength, line.duration) + Mathf.Max(0f, line.pauseAfter);
                yield return new WaitForSeconds(duration * Mathf.Max(.01f, dialoguePace));
            }
            if (generation != callGeneration || CallComplete || Ended) yield break;
            callRoutine = null;
            FinishCall();
        }

        public void ReturnHandset()
        {
            if (handset == null) return;
            if (!handset.isSelected)
            {
                if (desktopHeld == handset) DropDesktop();
                var body = handset.GetComponent<Rigidbody>();
                if (body != null && !body.isKinematic) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                handset.transform.SetPositionAndRotation(cradle != null ? cradle.position : handsetStart,
                    cradle != null ? cradle.rotation : handsetRotation);
            }
            if (PhoneConnected && !CallComplete) FinishCall();
        }

        void FinishCall()
        {
            if (CallComplete) return;
            ++callGeneration;
            if (callRoutine != null) { StopCoroutine(callRoutine); callRoutine = null; }
            if (phoneAudio != null) phoneAudio.Stop();
            if (hangupClip != null && phoneAudio != null) phoneAudio.PlayOneShot(hangupClip, .52f);
            PhoneConnected = false; CallComplete = true; stage = ExperienceStage.Afterglow;
            wordTarget = wallTexts.Length;
            Say("", 0f);
            if (endingRoutine == null) endingRoutine = StartCoroutine(Afterglow());
        }

        IEnumerator Afterglow()
        {
            yield return new WaitForSeconds(Mathf.Max(1f, contemplationSeconds));
            float duration = 5f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (fadeGroup != null) fadeGroup.alpha = Mathf.SmoothStep(0, 1, t / duration);
                if (roomAudio != null) roomAudio.volume = Mathf.Lerp(.18f, 0, t / duration);
                yield return null;
            }
            if (fadeGroup != null) fadeGroup.alpha = 1f;
            if (roomAudio != null) roomAudio.Stop();
            Ended = true; stage = ExperienceStage.Ended;
        }

        void UpdateWords()
        {
            for (int i = 0; i < wallTexts.Length; i++)
            {
                var word = wallTexts[i]; if (word == null) continue;
                float goal = i < wordTarget ? (CallComplete ? .58f : Mathf.Lerp(.16f, .4f, i / Mathf.Max(1f, wallTexts.Length - 1f))) : 0f;
                wordOpacity[i] = Mathf.MoveTowards(wordOpacity[i], goal, Time.deltaTime * .055f);
                Color color = word.color; color.a = wordOpacity[i]; word.color = color;
            }
        }

        public void Say(string message, float seconds = 5f)
        {
            if (subtitle == null) return;
            subtitle.text = message;
            lastMessageUntil = Time.time + seconds;
            if (head != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .1f) forward = head.transform.forward;
                subtitle.transform.position = head.transform.position + forward * 1.7f + Vector3.down * .22f;
                subtitle.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        void PulseHands(float amplitude, float duration)
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (left.isValid && left.TryGetHapticCapabilities(out var leftCaps) && leftCaps.supportsImpulse)
                left.SendHapticImpulse(0, amplitude, duration);
            if (right.isValid && right.TryGetHapticCapabilities(out var rightCaps) && rightCaps.supportsImpulse)
                right.SendHapticImpulse(0, amplitude, duration);
        }

        void LockVirtualTranslation()
        {
            if (movementLocked || xrOrigin == null) return;
            movementLocked = true;
            moveProviders = xrOrigin.GetComponentsInChildren<ContinuousMoveProvider>(true);
            moveWasEnabled = new bool[moveProviders.Length];
            for (int i = 0; i < moveProviders.Length; i++)
            {
                moveWasEnabled[i] = moveProviders[i].enabled;
                if (moveWasEnabled[i]) moveProviders[i].enabled = false;
            }
            teleportProviders = xrOrigin.GetComponentsInChildren<TeleportationProvider>(true);
            teleportWasEnabled = new bool[teleportProviders.Length];
            for (int i = 0; i < teleportProviders.Length; i++)
            {
                teleportWasEnabled[i] = teleportProviders[i].enabled;
                if (teleportWasEnabled[i]) teleportProviders[i].enabled = false;
            }
            // Disabling the authored targets also gives an unavailable ray indication and
            // prevents a teleport request from being queued until the card is picked up.
            teleportTargets = FindObjectsOfType<BaseTeleportationInteractable>(true);
            targetWasEnabled = new bool[teleportTargets.Length];
            for (int i = 0; i < teleportTargets.Length; i++)
            {
                targetWasEnabled[i] = teleportTargets[i].enabled;
                if (targetWasEnabled[i]) teleportTargets[i].enabled = false;
            }
        }

        void RestoreVirtualTranslation()
        {
            if (!movementLocked) return;
            movementLocked = false;
            for (int i = 0; i < moveProviders.Length; i++)
                if (moveProviders[i] != null && moveWasEnabled[i]) moveProviders[i].enabled = true;
            for (int i = 0; i < teleportProviders.Length; i++)
                if (teleportProviders[i] != null && teleportWasEnabled[i]) teleportProviders[i].enabled = true;
            for (int i = 0; i < teleportTargets.Length; i++)
                if (teleportTargets[i] != null && targetWasEnabled[i]) teleportTargets[i].enabled = true;
        }

        void RecoverDropped(XRGrabInteractable item, Vector3 position, Quaternion rotation)
        {
            if (item == null || item.isSelected || desktopHeld == item) { cardDroppedAt = -1; return; }
            bool outsideRoom = item.transform.position.y < -.6f || Vector3.Distance(item.transform.position, position) > 35f;
            bool onFloor = item.transform.position.y < .42f && position.y > .6f;
            if (onFloor && cardDroppedAt < 0) cardDroppedAt = Time.time;
            if (!onFloor) cardDroppedAt = -1;
            if (!outsideRoom && !(onFloor && Time.time > cardDroppedAt + 2.5f)) return;
            item.transform.SetPositionAndRotation(position, rotation);
            cardDroppedAt = -1;
            var body = item.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }

        /// <summary>The scene doorway calls this; only already-saved scenes and objects are loaded.</summary>
        public void RequestTransition(string destination = null)
        {
            if (transitioning || Ended || !CardTaken) return;
            string target = string.IsNullOrWhiteSpace(destination) ? nextSceneName : destination;
            if (string.IsNullOrWhiteSpace(target)) return;
            transitioning = true;
            HomecomingSession.transferPending = true;
            HomecomingSession.cardTaken = CardTaken;
            HomecomingSession.cardAuthorized = CardAuthorized;
            HomecomingSession.wallWordCount = wordTarget;
            HomecomingSession.observationsMask = 0;
            for (int i = 0; i < observed.Length; i++) if (observed[i]) HomecomingSession.observationsMask |= 1 << i;
            StartCoroutine(Transition(target));
        }

        IEnumerator Transition(string destination)
        {
            for (float time = 0; time < 1.1f; time += Time.deltaTime)
            {
                if (fadeGroup != null) fadeGroup.alpha = Mathf.SmoothStep(0, 1, time / 1.1f);
                yield return null;
            }
            if (fadeGroup != null) fadeGroup.alpha = 1;
            AsyncOperation load = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
            if (load == null) { transitioning = false; yield break; }
            while (!load.isDone) yield return null;
        }

        void LoadDialogue()
        {
            try
            {
                if (dialogueScript != null) lines = JsonUtility.FromJson<DialogueScript>(dialogueScript.text).lines;
            }
            catch (Exception exception) { Debug.LogWarning("[HomecomingVR] Dialogue asset: " + exception.Message); }
            if (lines != null && lines.Length > 0) return;
            lines = new[] {
                new DialogueLine { speaker = "母亲", text = "喂？还在学校吗？", duration = 4, pauseAfter = 6 },
                new DialogueLine { speaker = "我", text = "……嗯。", duration = 3, pauseAfter = 6 },
                new DialogueLine { speaker = "母亲", text = "鼻子还难受吗？校医开的药，记得吃。", duration = 7, pauseAfter = 5 },
                new DialogueLine { speaker = "我", text = "吃过了。", duration = 3, pauseAfter = 6 },
                new DialogueLine { speaker = "母亲", text = "饭也要吃，别总是凑合。", duration = 5, pauseAfter = 6 },
                new DialogueLine { speaker = "我", text = "知道。", duration = 3, pauseAfter = 6 },
                new DialogueLine { speaker = "母亲", text = "快考试了，再坚持一下。", duration = 5, pauseAfter = 7 },
                new DialogueLine { speaker = "我", text = "……妈。", duration = 3, pauseAfter = 8 },
                new DialogueLine { speaker = "母亲", text = "嗯？", duration = 2, pauseAfter = 8 },
                new DialogueLine { speaker = "我", text = "没什么。", duration = 3, pauseAfter = 7 },
                new DialogueLine { speaker = "母亲", text = "家里今天煮了汤。等你放假，回来再煮。", duration = 8, pauseAfter = 7 },
                new DialogueLine { speaker = "母亲", text = "早点休息。外面冷，衣服穿好。", duration = 6, pauseAfter = 7 }
            };
        }

        void UpdateDesktop()
        {
            if (head == null || xrOrigin == null || Ended) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue(); desktopYaw += delta.x * .11f;
                desktopPitch = Mathf.Clamp(desktopPitch - delta.y * .11f, -75f, 70f);
                xrOrigin.rotation = Quaternion.Euler(0, desktopYaw, 0);
                head.transform.localRotation = Quaternion.Euler(desktopPitch, 0, 0);
            }
            if (keyboard == null) return;
            Vector2 input = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            if (!CardTaken) input = Vector2.zero;
            Vector3 forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(head.transform.right, Vector3.up).normalized;
            Vector3 motion = (forward * input.y + right * input.x).normalized * (1.15f * Time.deltaTime);
            var controller = xrOrigin.GetComponent<CharacterController>();
            if (controller != null && controller.enabled) controller.Move(motion + Vector3.down * (2f * Time.deltaTime));
            else xrOrigin.position += motion;
            if (keyboard.rKey.wasPressedThisFrame && desktopHeld != null)
            {
                bool receiver = desktopHeld == handset;
                DropDesktop();
                if (receiver) { releaseAt = -1; ReturnHandset(); }
            }
            if (!keyboard.eKey.wasPressedThisFrame) return;
            if (Physics.Raycast(head.transform.position, head.transform.forward, out var hit, 3f, ~0, QueryTriggerInteraction.Collide))
            {
                var point = hit.collider.GetComponentInParent<HomecomingObservation>();
                if (point != null) { point.Discover(); return; }
                var interaction = hit.collider.GetComponentInParent<XRGrabInteractable>();
                if (card != null && interaction == card)
                {
                    if (desktopHeld == card) DropDesktop(); else { HoldDesktop(card); TakeCard(); }
                    return;
                }
                if (handset != null && interaction == handset)
                {
                    if (desktopHeld == handset) { DropDesktop(); ReturnHandset(); }
                    else { HoldDesktop(handset); LiftHandset(); }
                    return;
                }
                if (CardTaken && !CardAuthorized && cardReader != null && Vector3.Distance(hit.point, cardReader.position) < .7f)
                { SwipeCard(); return; }
            }
            if (desktopHeld == handset) { DropDesktop(); ReturnHandset(); }
            else if (desktopHeld == card && cardReader != null && Vector3.Distance(head.transform.position, cardReader.position) < 2.4f) SwipeCard();
        }

        void HoldDesktop(XRGrabInteractable item)
        {
            if (item == null || desktopHold == null) return;
            if (desktopHeld != null) DropDesktop();
            desktopHeld = item;
            var body = item.GetComponent<Rigidbody>(); if (body != null) body.isKinematic = true;
            item.transform.SetParent(desktopHold, true); item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
        }

        void DropDesktop()
        {
            if (desktopHeld == null) return;
            var item = desktopHeld; desktopHeld = null;
            item.transform.SetParent(null, true);
            var body = item.GetComponent<Rigidbody>(); if (body != null) body.isKinematic = false;
        }
    }
}
