using System;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Giờ game. Một ngày làm việc 9:00–18:00 kéo dài <see cref="realSecondsPerDay"/> giây thực (Mục 3).
    /// <see cref="Now"/> là thời điểm tuyệt đối (giờ, tính cả ngày) để deadline có thể kéo sang ngày sau.
    /// </summary>
    public class GameClock : MonoBehaviour
    {
        public const float NormalEnd = 18f;

        public float startHour = 9f;
        public float endHour = NormalEnd;
        public float realSecondsPerDay = 300f;
        public int day = 1;
        public int daysPerWeek = 5;
        public bool running;
        [Tooltip("Tự chạy khi Start (tắt khi môi trường điều khiển)")] public bool autoStart;

        [SerializeField] float _hour = 9f;

        public float Hour => _hour;
        public float Now => (day - 1) * 24f + _hour;
        public float Day01 => Mathf.InverseLerp(startHour, endHour, _hour);
        public bool IsOvertime => _hour > NormalEnd;
        /// <summary>Tốc độ giờ game/giây; giữ theo ngày chuẩn 9h dù có làm thêm hay về sớm.</summary>
        public float GameHoursPerSecond => (NormalEnd - startHour) / Mathf.Max(1f, realSecondsPerDay);

        public event Action<int> DayStarted;
        public event Action<int> DayEnded;

        void Start()
        {
            if (autoStart) BeginDay(day);
        }

        void Update()
        {
            if (!running) return;
            _hour += Time.deltaTime * GameHoursPerSecond;
            if (_hour < endHour) return;
            _hour = endHour;
            running = false;
            DayEnded?.Invoke(day);
        }

        public void BeginDay(int d)
        {
            day = d;
            _hour = startHour;
            running = true;
            DayStarted?.Invoke(day);
        }

        public void StartNextDay() => BeginDay(day + 1);

        public static string FormatTime(float hourOfDay) =>
            $"{(int)hourOfDay:00}:{(int)((hourOfDay % 1f) * 60f):00}";

        public string Format() => $"Ngày {day} {FormatTime(_hour)}";
    }
}
