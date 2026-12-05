#if MASGAME_SELFTEST
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace MASGame
{
    /// <summary>
    /// Tự chơi hết ngày 1 có hướng dẫn rồi thoát. CHỈ có trong bản build thử (GameBuilder.BuildSelfTest), không có trong bản phát hành.
    /// Bấm nút bằng raycast của EventSystem tại vị trí thật trên màn hình, nên nút bị lớp tối che sẽ bị báo lỗi.
    /// Ảnh và nhật ký nằm trong thư mục truyền qua -shots.
    /// </summary>
    public class TutorialSelfTest : MonoBehaviour
    {
        string _dir;
        int _errors;
        StreamWriter _log;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!GameSettings.HasArg("-shots")) return;
            var go = new GameObject("TutorialSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<TutorialSelfTest>().StartCoroutine("Run");
        }

        void Log(string s) { _log.WriteLine($"{Time.realtimeSinceStartup,7:0.0}s  {s}"); _log.Flush(); }
        void Fail(string s) { _errors++; Log("LỖI: " + s); }
        void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));

        IEnumerator Run()
        {
            _dir = GameSettings.Arg("-shots", "shots");
            Directory.CreateDirectory(_dir);
            _log = new StreamWriter(Path.Combine(_dir, "selftest.txt"));
            Application.logMessageReceived += (msg, st, type) => { if (type == LogType.Exception || type == LogType.Error) Fail(msg + "\n" + st); };
            int oldPref = PlayerPrefs.GetInt(Tutorial.PrefKey, 0);

            yield return new WaitForSecondsRealtime(2f);
            Shot("00_menu");
            yield return new WaitForSecondsRealtime(0.5f);
            GameSettings.mode = GameMode.Single;
            GameSettings.aiConfig = AIConfig.MAPOCA_Full;
            GameSettings.startedFromMenu = true;
            GameSettings.forceTutorial = true;
            SceneManager.LoadScene("Office");
            yield return new WaitForSecondsRealtime(2f);

            var tut = FindFirstObjectByType<Tutorial>();
            var env = FindFirstObjectByType<OfficeEnvironment>();
            var hud = FindFirstObjectByType<GameHUD>();
            if (tut == null) { Fail("không thấy hướng dẫn"); yield return Quit(oldPref); yield break; }

            int last = -1;
            float stepStart = 0f;
            while (tut != null && !tut.FreePlay)
            {
                if (tut.StepIndex != last)
                {
                    last = tut.StepIndex;
                    stepStart = Time.realtimeSinceStartup;
                    yield return new WaitForSecondsRealtime(0.5f);
                    Log($"bước {last + 1}/{tut.StepCount} \"{tut.StepTitle}\"  giờ game {GameClock.FormatTime(env.clock.Hour)}");
                    Shot($"{last + 1:00}_a");
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                if (Time.realtimeSinceStartup - stepStart > 90f) { Fail($"kẹt ở bước {last + 1}"); yield return Quit(oldPref); yield break; }
                var target = tut.NextClick;
                if (target == null) { yield return new WaitForSecondsRealtime(0.2f); continue; }
                bool wasDone = tut.StepDone;
                Click(Center(target), target, $"bước {last + 1}");
                yield return new WaitForSecondsRealtime(0.4f);
                if (tut != null && tut.StepIndex == last && tut.StepDone && !wasDone)
                {
                    Log($"    xong: {tut.BarText}");
                    Shot($"{last + 1:00}_b");
                    yield return new WaitForSecondsRealtime(0.3f);
                }
            }

            Log($"TỰ CHƠI từ {GameClock.FormatTime(env.clock.Hour)}, tốc độ {Time.timeScale}x, còn {env.spawner.PlannedLeft} việc trong kế hoạch");
            Click(Center(hud.SpeedButton(4f)), hud.SpeedButton(4f), "4x");
            string hint = "";
            int shots = 0;
            while (env.clock.running)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (tut == null || !env.clock.running) break;
                if (tut.BarText != hint)
                {
                    hint = tut.BarText;
                    Log($"{GameClock.FormatTime(env.clock.Hour)}  {hint}");
                    if (shots < 6) Shot($"free_{++shots}");
                }
                if (tut.HintCenter is Vector2 p) Click(p, null, "gợi ý");
            }
            yield return new WaitForSecondsRealtime(1f);
            Shot("99_report");
            yield return new WaitForSecondsRealtime(0.7f);
            var s = env.board.stats;
            Log($"HẾT NGÀY: đúng hạn {s.completedOnTime}, trễ {s.overdue}, khách {s.clientsServed}/{s.clients}, khen {env.praiseCount}");
            yield return Quit(oldPref);
        }

        IEnumerator Quit(int oldPref)
        {
            PlayerPrefs.SetInt(Tutorial.PrefKey, oldPref);   // không làm mất hướng dẫn lần đầu của người chơi thật
            PlayerPrefs.Save();
            Log(_errors == 0 ? "KẾT QUẢ: ĐẠT" : $"KẾT QUẢ: {_errors} LỖI");
            yield return new WaitForSecondsRealtime(0.5f);
            _log.Close();
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        static Vector2 Center(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return (c[0] + c[2]) * 0.5f;
        }

        void Click(Vector2 pos, RectTransform expected, string what)
        {
            var data = new PointerEventData(EventSystem.current) { position = pos, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            var handler = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
            if (handler == null) { Fail($"{what}: không bấm được tại {pos} (trúng {(hits.Count > 0 ? hits[0].gameObject.name : "không gì cả")})"); return; }
            if (expected != null && handler != expected.gameObject) { Fail($"{what}: bấm trúng {handler.name} thay vì {expected.name}"); return; }
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
        }
    }
}
#endif
