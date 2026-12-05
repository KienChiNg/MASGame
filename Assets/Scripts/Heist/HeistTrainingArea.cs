using UnityEngine;

namespace MASGame.Heist
{
    /// <summary>Scene huấn luyện: nhiều màn đột nhập chạy song song, mỗi màn một nhóm MA-POCA. "comm" do mlagents-learn gửi xuống.</summary>
    public class HeistTrainingArea : MonoBehaviour
    {
        public GameObject arenaPrefab;
        public int arenas = 8;
        public int columns = 4;

        void Start()
        {
            Application.runInBackground = true;
            int n = int.Parse(GameSettings.Arg("-arenas", arenas.ToString()));
            for (int i = 0; i < n; i++)
            {
                var go = Instantiate(arenaPrefab, new Vector3((i % columns) * 44f, -(i / columns) * 31f, 0f), Quaternion.identity, transform);
                go.name = $"Arena_{i}";
                go.GetComponent<HeistEnv>().Setup(HeistMode.Train, GuardBrain.Full, 1000 + i * 17, false);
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
