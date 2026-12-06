using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

public class BackendSync : MonoBehaviour
{
    public static BackendSync Instance;

    [Header("Backend Settings")]
    [Tooltip("Fallback URL if CMVR_BackendUrl is not set in Main Menu Server Config.")]
    public string backendUrl = "http://localhost:3000/api/sessions";

    [SerializeField] private int requestTimeoutSeconds = 8;

    private const string PrefTraineeId = "CMVR_TraineeId";
    private const string PrefBackendUrl = "CMVR_BackendUrl";

    private string queueFilePath;
    private string historyFilePath;
    private bool isFlushingQueue;

    [Serializable]
    public class SessionData
    {
        public string traineeId;
        public string mode;
        public int score;
        public int totalAnswered;
        public string deviceModel;
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            queueFilePath = Path.Combine(Application.persistentDataPath, "offline_queue.jsonl");
            historyFilePath = Path.Combine(Application.persistentDataPath, "offline_scores.json");

            // Attempt to flush any previously queued offline sessions on startup
            StartCoroutine(FlushOfflineQueue());
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Standard 2-argument entry point called by MineSimulationManager,
    /// BlastingSimulationManager, and ImageTargetHandler.
    /// </summary>
    public void SaveAndSyncScore(int finalScore, int totalQuestions)
    {
        string detectedMode = DetectCurrentMode();
        SaveAndSyncScore(finalScore, totalQuestions, detectedMode);
    }

    /// <summary>
    /// Optional overload allowing explicit mode specification ("AR" or "VR").
    /// </summary>
    public void SaveAndSyncScore(int finalScore, int totalQuestions, string modeOverride)
    {
        string activeTraineeId = PlayerPrefs.GetString(PrefTraineeId, "").Trim();
        if (string.IsNullOrEmpty(activeTraineeId))
        {
            activeTraineeId = "EMP-1042";
        }

        string normalizedMode = (!string.IsNullOrEmpty(modeOverride) &&
                                 modeOverride.Equals("AR", StringComparison.OrdinalIgnoreCase))
            ? "AR"
            : "VR";

        SessionData data = new SessionData
        {
            traineeId = activeTraineeId,
            mode = normalizedMode,
            score = Mathf.Max(0, finalScore),
            totalAnswered = Mathf.Max(0, totalQuestions),
            deviceModel = string.IsNullOrEmpty(SystemInfo.deviceModel) ? "Unknown Device" : SystemInfo.deviceModel
        };

        string jsonData = JsonUtility.ToJson(data);

        // 1. OFFLINE FIRST: Append to audit log and pending sync queue
        try
        {
            File.AppendAllText(historyFilePath, jsonData + "\n");
            File.AppendAllText(queueFilePath, jsonData + "\n");
            Debug.Log($"[BackendSync] Saved offline ({data.traineeId} | {data.mode} | {data.score}/{data.totalAnswered})");
        }
        catch (Exception ex)
        {
            Debug.LogError("[BackendSync] Failed writing local offline file: " + ex.Message);
        }

        // 2. Flush pending queue (including this session) to Node.js / MongoDB
        if (!isFlushingQueue)
        {
            StartCoroutine(FlushOfflineQueue());
        }
    }

    /// <summary>
    /// Allows MainMenuController's Server Config modal to trigger an immediate retry.
    /// </summary>
    public void TriggerManualSync()
    {
        if (!isFlushingQueue)
        {
            StartCoroutine(FlushOfflineQueue());
        }
    }

    private string DetectCurrentMode()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (!string.IsNullOrEmpty(sceneName) &&
            sceneName.IndexOf("AR", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "AR";
        }
        return "VR";
    }

    private string ResolveSessionsEndpoint()
    {
        string savedBase = PlayerPrefs.GetString(PrefBackendUrl, "").Trim();
        string rawUrl = !string.IsNullOrEmpty(savedBase) ? savedBase : backendUrl.Trim();

        if (!rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            rawUrl = "http://" + rawUrl;
        }

        rawUrl = rawUrl.TrimEnd('/');

        if (!rawUrl.EndsWith("/api/sessions", StringComparison.OrdinalIgnoreCase))
        {
            rawUrl += "/api/sessions";
        }

        return rawUrl;
    }

    private IEnumerator FlushOfflineQueue()
    {
        if (isFlushingQueue) yield break;
        if (!File.Exists(queueFilePath)) yield break;

        isFlushingQueue = true;

        string[] lines;
        try
        {
            lines = File.ReadAllLines(queueFilePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[BackendSync] Could not read offline queue: " + ex.Message);
            isFlushingQueue = false;
            yield break;
        }

        List<string> remaining = new List<string>();
        string endpoint = ResolveSessionsEndpoint();
        bool networkFailed = false;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            if (networkFailed)
            {
                remaining.Add(line);
                continue;
            }

            using (UnityWebRequest request = new UnityWebRequest(endpoint, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(line);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = requestTimeoutSeconds;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[BackendSync] Synced session to {endpoint}");
                }
                else
                {
                    Debug.LogWarning($"[BackendSync] Offline or unreachable ({endpoint}): {request.error}");
                    remaining.Add(line);
                    networkFailed = true; // Stop spamming remaining items until next retry
                }
            }
        }

        try
        {
            if (remaining.Count == 0)
            {
                if (File.Exists(queueFilePath)) File.Delete(queueFilePath);
            }
            else
            {
                File.WriteAllLines(queueFilePath, remaining.ToArray());
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[BackendSync] Failed updating offline queue file: " + ex.Message);
        }

        isFlushingQueue = false;
    }
}