using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Scene huấn luyện (Mục 6.4): nhiều văn phòng giống nhau chạy song song, mỗi văn phòng là một
    /// nhóm MA-POCA riêng. Curriculum (số nhân viên, loại ticket, sự kiện, giao tiếp) do mlagents-learn gửi xuống.
    /// </summary>
    public class TrainingArea : MonoBehaviour
    {
        public GameObject officePrefab;
        public int offices = 8;
        public int columns = 4;
        [Tooltip("Một ngày game kéo dài bao nhiêu giây (trước khi nhân time-scale). Phải bằng lúc chơi/thử nghiệm (300) " +
                 "vì tốc độ đi bộ tính theo giây: ngày ngắn hơn làm việc đi lại tốn giờ game hơn.")]
        public float realSecondsPerDay = 300f;

        void Start()
        {
            Application.runInBackground = true;
            GameSettings.mode = GameMode.Training;
            int n = int.Parse(GameSettings.Arg("-offices", offices.ToString()));
            for (int i = 0; i < n; i++)
            {
                var go = Instantiate(officePrefab, new Vector3((i % columns) * 44f, -(i / columns) * 31f, 0f), Quaternion.identity, transform);
                go.name = $"Office_{i}";
                var env = go.GetComponent<OfficeEnvironment>();
                env.Setup(GameMode.Training, AIConfig.MAPOCA_Full, 6, 1000 + i * 17, realSecondsPerDay);
            }
            var cam = Camera.main;
            if (cam != null)
            {
                int rows = Mathf.CeilToInt(n / (float)columns);
                float w = Mathf.Min(n, columns) * 44f, h = rows * 31f;
                cam.transform.position = new Vector3(w / 2f - 2f, -h / 2f + 31f - 2f, -10f);
                cam.orthographicSize = Mathf.Max(h / 2f, w / (2f * cam.aspect)) + 1f;
            }
        }
    }
}
