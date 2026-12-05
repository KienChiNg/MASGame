using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    public enum Activity { Idle, Walking, Working, Resting, Socializing, Meeting, Reviewing, Absent }

    /// <summary>
    /// Trạng thái của một NPC Nhân viên (Mục 5.1–5.3). Bộ não (FSM hoặc ML-Agents) ra quyết định,
    /// <see cref="EmployeeController"/> thực thi; lớp này chỉ giữ chỉ số và công thức.
    /// </summary>
    public class Employee : MonoBehaviour
    {
        public int id;
        public string displayName;

        [Header("Kỹ năng (1-5)")]
        [Range(1, 5)] public int skillCode = 3;
        [Range(1, 5)] public int skillDesign = 3;
        [Range(1, 5)] public int skillTest = 3;

        [Header("Chỉ số (0-100)")]
        [Range(0, 100)] public float energy = 100f;
        [Range(0, 100)] public float social = 20f;
        [Range(0, 100)] public float stress = 10f;
        [Range(-1, 1)] public float mood;

        [Header("Tính cách và quan hệ")]
        public List<PersonalityTrait> traits = new List<PersonalityTrait>();
        public int friendId = -1;
        public int rivalId = -1;

        [Header("Trạng thái")]
        public int currentTicketId = -1;
        public Activity activity;
        public bool isPresent = true;       // false: ốm / đã về
        public int department;              // 0 / 1 (chế độ 2 người chơi)
        [Tooltip("Hệ số tốc độ do môi trường tính (đối thủ ngồi gần, họp, khen...)")] public float speedMultiplier = 1f;
        [System.NonSerialized] public float coffeeBoost = 1f;   // vừa lấy cà phê ở máy mua thêm: cả lần nghỉ hồi năng lượng nhanh hơn
        public float moodBonus;             // khen thưởng, làm cùng bạn thân (giảm dần)

        [Header("Tham chiếu")]
        public OfficeEnvironment env;
        public EmployeeMotor motor;
        public EmployeeController controller;
        public StatusIcon icon;

        public OfficeGrid Office => env.grid;
        public KanbanBoard Board => env.board;
        public GameClock Clock => env.clock;
        public Ticket CurrentTicket => currentTicketId >= 0 ? env.board.Get(currentTicketId) : null;

        public int Skill(TicketType t) => t switch
        {
            TicketType.Design => skillDesign,
            TicketType.Test => skillTest,
            TicketType.Client => 3,          // tiếp khách: ai cũng làm được như nhau
            _ => skillCode,
        };

        public bool Has(PersonalityTrait t) => traits.Contains(t);

        /// <summary>Tốc độ làm việc (điểm công việc / giờ game) cho một loại ticket.</summary>
        public float WorkRate(TicketType t)
        {
            float rate = 4f * Skill(t) * speedMultiplier;
            if (stress > 70f) rate *= 0.75f;            // stress cao làm chậm
            if (energy < 10f) rate *= 0.5f;
            if (Has(PersonalityTrait.Perfectionist)) rate *= 0.85f;
            if (Has(PersonalityTrait.Hardworking)) rate *= 1.05f;
            if (t == TicketType.Client && Has(PersonalityTrait.Extrovert)) rate *= 1.5f;   // người hướng ngoại tiếp khách nhanh
            return rate;
        }

        /// <summary>Xác suất ticket có lỗi ẩn khi hoàn thành (stress cao dễ sai, Cầu toàn ít sai).</summary>
        public float BugChance => Mathf.Clamp01(0.12f + stress / 300f - (Has(PersonalityTrait.Perfectionist) ? 0.08f : 0f));

        /// <summary>Cập nhật nhu cầu theo hoạt động; <paramref name="hours"/> là số giờ game trôi qua.</summary>
        public void TickNeeds(float hours, Activity a)
        {
            if (hours <= 0f) return;
            activity = a;
            float lazy = Has(PersonalityTrait.Lazy) ? 1.5f : 1f;
            float extro = Has(PersonalityTrait.Extrovert) ? 1.8f : 1f;

            social += 7f * extro * hours;
            var spot = motor != null ? motor.CurrentPoint : null;
            float calm = spot != null ? spot.stressBoost : 1f, mingle = spot != null ? spot.socialBoost : 1f;
            switch (a)
            {
                case Activity.Working:
                case Activity.Reviewing:
                    energy -= 10f * lazy * hours;
                    stress += 2.5f * hours;
                    break;
                case Activity.Walking:
                    energy -= 1.5f * lazy * hours;
                    break;
                case Activity.Resting:
                    energy += 50f * coffeeBoost * hours;
                    stress -= 8f * calm * hours;
                    break;
                case Activity.Socializing:
                    energy += 12f * (Has(PersonalityTrait.Lazy) ? 1.3f : 1f) * hours;
                    stress -= 22f * calm * hours;
                    social -= 40f * mingle * hours;
                    break;
                case Activity.Meeting:
                    social -= 20f * hours;
                    stress -= 4f * hours;
                    break;
            }
            if (Clock != null && Clock.IsOvertime && a != Activity.Absent) stress += 6f * hours; // làm thêm giờ
            moodBonus = Mathf.MoveTowards(moodBonus, 0f, 0.15f * hours);
            energy = Mathf.Clamp(energy, 0f, 100f);
            social = Mathf.Clamp(social, 0f, 100f);
            stress = Mathf.Clamp(stress, 0f, 100f);
            mood = Mathf.Clamp((energy - 50f) / 100f - (stress - 30f) / 80f - Mathf.Max(0f, social - 60f) / 120f + moodBonus, -1f, 1f);
        }

        public void Randomize(System.Random rng, int employeeCount)
        {
            skillCode = rng.Next(1, 6);
            skillDesign = rng.Next(1, 6);
            skillTest = rng.Next(1, 6);
            ResetNeeds(rng);

            traits.Clear();
            var all = (PersonalityTrait[])System.Enum.GetValues(typeof(PersonalityTrait));
            int n = rng.Next(2, 4);
            while (traits.Count < n)
            {
                var t = all[rng.Next(all.Length)];
                if (!traits.Contains(t)) traits.Add(t);
            }
            friendId = -1;
            rivalId = -1;
            if (employeeCount > 1)
            {
                friendId = (id + 1 + rng.Next(employeeCount - 1)) % employeeCount;
                if (employeeCount > 2 && rng.NextDouble() < 0.5)
                {
                    do rivalId = rng.Next(employeeCount); while (rivalId == id || rivalId == friendId);
                }
            }
        }

        public void ResetNeeds(System.Random rng)
        {
            energy = 80f + (float)rng.NextDouble() * 20f;
            social = (float)rng.NextDouble() * 35f;
            stress = (float)rng.NextDouble() * 20f;
            moodBonus = 0f;
            mood = 0f;
        }

        public static string TraitName(PersonalityTrait t) => t switch
        {
            PersonalityTrait.Hardworking => "Chăm chỉ",
            PersonalityTrait.Extrovert => "Hướng ngoại",
            PersonalityTrait.Competitive => "Cạnh tranh",
            PersonalityTrait.Lazy => "Lười",
            PersonalityTrait.Helpful => "Hay giúp đỡ",
            _ => "Cầu toàn",
        };
    }
}
