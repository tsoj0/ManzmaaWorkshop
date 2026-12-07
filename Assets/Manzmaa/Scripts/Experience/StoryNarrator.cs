using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Grandma Manzmaa tells the story as you play: at each step of the felt-making a storybook line
/// (Mongolian + English) appears on a small felt caption panel in front of you, followed by a short
/// "what to do now" hint. Each line has an optional voice clip slot for recordings.
/// </summary>
public class StoryNarrator : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        public ExperienceEvents.Beat beat;
        [TextArea] public string mn;
        [TextArea] public string en;
        [Tooltip("Optional voice-over. Empty = caption only.")]
        public AudioClip voice;
        public bool isHint;
    }

    [SerializeField] private CanvasGroup panel;
    [SerializeField] private TMP_Text mnText;
    [SerializeField] private TMP_Text enText;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private float secondsPerChar = 0.055f;
    [SerializeField] private float minSeconds = 4.5f;
    [SerializeField] private float fade = 0.6f;
    [SerializeField] private List<Line> lines = new List<Line>();

    private readonly Queue<Line> _queue = new Queue<Line>();
    private bool _playing;

    private void Start()
    {
        if (panel != null) { panel.alpha = 0f; panel.gameObject.SetActive(false); }
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat += OnBeat;
    }

    private void OnDestroy()
    {
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat -= OnBeat;
    }

    private void OnBeat(ExperienceEvents.Beat b)
    {
        foreach (var l in lines) if (l.beat == b) _queue.Enqueue(l);
        if (!_playing && _queue.Count > 0) StartCoroutine(PlayQueue());
    }

    private IEnumerator PlayQueue()
    {
        _playing = true;
        // let the screen fade / phase transition settle first
        yield return new WaitForSeconds(1.2f);
        panel.gameObject.SetActive(true);
        var follow = panel.GetComponent<LazyFollowPanel>();
        if (follow != null) follow.Snap();
        while (_queue.Count > 0)
        {
            var l = _queue.Dequeue();
            mnText.text = l.mn;
            enText.text = l.en;
            mnText.fontStyle = enText.fontStyle = l.isHint ? FontStyles.Bold : FontStyles.Normal;
            float hold = Mathf.Max(minSeconds, (l.en.Length + l.mn.Length * 0.5f) * secondsPerChar);
            if (l.voice != null && voiceSource != null)
            {
                voiceSource.clip = l.voice; voiceSource.Play();
                hold = Mathf.Max(hold, l.voice.length + 0.5f);
            }
            yield return Fade(1f);
            yield return new WaitForSeconds(hold);
            yield return Fade(0f);
        }
        panel.gameObject.SetActive(false);
        _playing = false;
    }

    private IEnumerator Fade(float to)
    {
        float from = panel.alpha, t = 0f;
        while (t < fade) { t += Time.deltaTime; panel.alpha = Mathf.Lerp(from, to, t / fade); yield return null; }
        panel.alpha = to;
    }

    /// <summary>The default script (used by the builder): the storybook captions + hints.</summary>
    public static List<Line> DefaultLines() => new List<Line>
    {
        L(ExperienceEvents.Beat.Shearing, "Энэ бол манай гэр. Жилийн дөрвөн улиралд биднийг хамгаалдаг өлгий минь.",
          "This is our ger, our home and protector in every season of the year."),
        L(ExperienceEvents.Beat.Shearing, "Эсгий хийхийн тулд эхлээд хонио хяргана. Санаа зоволтгүй, өвдөхгүй — шинээр үс засуулж байгаа юм шиг.",
          "So to make felt, we start shearing the sheep. No worries, it won't hurt them — it's like giving them a fresh haircut."),
        H(ExperienceEvents.Beat.Shearing, "Урлангийн гэрийн самбараас хяргах машинаа аваад хонь руу оч.",
          "Take the clippers from the board in the workshop ger, then follow the felt dots to the sheep."),
        L(ExperienceEvents.Beat.Beating, "Шинээр хяргасан ноос жижигхэн үүл шиг хөөсөрч, урлахад бэлэн боллоо.",
          "The freshly gathered wool rises like little clouds, ready for crafting."),
        L(ExperienceEvents.Beat.Beating, "Бүх гэр бүл хамтдаа ноос савна. Эмээ ерөөл тавьж, аз жаргал хүсэн сүү өргөнө.",
          "The whole family beats the wool together as Grandma blesses it and sprinkles milk for good fortune."),
        H(ExperienceEvents.Beat.Beating, "Самбараас хоёр саваагаа аваад ноосоо савж эхэл.",
          "Take the two sticks from the board and beat the wool until it's fluffy."),
        L(ExperienceEvents.Beat.Felting, "Дараа нь ноосоо өргөн дэлгэж, эсгий хийхэд бэлтгэнэ.",
          "Then they spread the wool wide, preparing it for the felt to take shape."),
        H(ExperienceEvents.Beat.Felting, "Самбараас усны лонхоо аваад хуучин эсгийгээ норго.",
          "Take the water bottle from the board and wet the old felt."),
        L(ExperienceEvents.Beat.Rolling, "Норгосны дараа чанга өнхрүүлнэ. Эсгий хүндрэх тусам инээд хөөр нэмэгдэнэ.",
          "Once soaked, they roll it tightly, laughing as the felt grows heavier and heavier."),
        L(ExperienceEvents.Beat.Finished, "Нар шингэх үед Манзмаа эмээ бэлэн болсон эсгийгээ бахархан, ядарсан ч инээмсэглэн дэлгэнэ.",
          "By sunset, Grandma Manzmaa unrolls the finished felt with pride and a tired smile."),
        H(ExperienceEvents.Beat.Finished, "Амьдардаг гэр лүүгээ буцаж, өөрийн хийсэн эсгийг хараарай.",
          "Go back to the living ger to see the felt you made."),
    };

    private static Line L(ExperienceEvents.Beat b, string mn, string en) => new Line { beat = b, mn = mn, en = en };
    private static Line H(ExperienceEvents.Beat b, string mn, string en) => new Line { beat = b, mn = mn, en = en, isHint = true };

    public void SetLines(List<Line> l) => lines = l;
}
