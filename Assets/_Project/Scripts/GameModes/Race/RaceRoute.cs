using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The race route: an empty object whose CHILDREN are RaceCheckpoints. Cars must pass the
/// checkpoints in Hierarchy order; the last one is the finish line. With more than one lap,
/// cars go round again after the finish line until all laps are done.
///
/// Other race scripts (countdown, AI rivals, HUD, leaderboard) read progress from here and
/// listen to the events below.
/// </summary>
public class RaceRoute : MonoBehaviour
{
    [Tooltip("1 = point-to-point race. More = circuit: the finish line is also the start line.")]
    [Min(1)][SerializeField] private int laps = 1;

    public int Laps => laps;
    public IReadOnlyList<RaceCheckpoint> Checkpoints => checkpoints;

    /// <summary>A car passed its next checkpoint (correct order).</summary>
    public event Action<SimpleCarController, RaceCheckpoint> CheckpointPassed;
    /// <summary>A car drove through a checkpoint further ahead: it skipped one.</summary>
    public event Action<SimpleCarController, RaceCheckpoint> CheckpointMissed;
    /// <summary>A car finished a lap (not the last one). The int is the new lap number (1-based).</summary>
    public event Action<SimpleCarController, int> LapStarted;
    /// <summary>A car crossed the finish line on its last lap.</summary>
    public event Action<SimpleCarController> CarFinished;

    private readonly List<RaceCheckpoint> checkpoints = new List<RaceCheckpoint>();

    private class Progress
    {
        public int lap;      // laps already completed
        public int next;     // index of the checkpoint the car must pass next
        public bool finished;
    }

    private readonly Dictionary<SimpleCarController, Progress> progress = new Dictionary<SimpleCarController, Progress>();

    private void Awake()
    {
        GetComponentsInChildren(checkpoints); // Hierarchy order = race order
        for (int i = 0; i < checkpoints.Count; i++) checkpoints[i].Index = i;

        if (checkpoints.Count == 0)
            Debug.LogError("RaceRoute has no checkpoints. Add RaceCheckpoint objects as children.", this);
        else if (!checkpoints[checkpoints.Count - 1].IsFinishLine)
            Debug.LogWarning("The last checkpoint of the RaceRoute should have 'Is Finish Line' ticked.", this);
    }

    private Progress Get(SimpleCarController car)
    {
        if (!progress.TryGetValue(car, out Progress p))
        {
            p = new Progress();
            progress.Add(car, p);
        }
        return p;
    }

    /// <summary>Called by a RaceCheckpoint when a car drives into it.</summary>
    public void OnCarEntered(SimpleCarController car, RaceCheckpoint checkpoint)
    {
        Progress p = Get(car);
        if (p.finished) return;

        int last = checkpoints.Count - 1;
        int hit = checkpoint.Index;

        if (hit == p.next)
        {
            CheckpointPassed?.Invoke(car, checkpoint);
            if (hit < last)
            {
                p.next++;
            }
            else if (p.lap + 1 >= laps)
            {
                p.lap = laps;
                p.finished = true;
                CarFinished?.Invoke(car);
            }
            else
            {
                p.lap++;
                p.next = 0;
                LapStarted?.Invoke(car, p.lap + 1);
            }
            return;
        }

        // Cars start just behind the finish line on a circuit: crossing it at the start is fine.
        bool startCrossing = hit == last && p.next == 0;
        // Driving through a checkpoint further ahead = one was skipped. Going back through an
        // old one is ignored.
        if (hit > p.next && !startCrossing) CheckpointMissed?.Invoke(car, checkpoint);
    }

    /// <summary>The checkpoint this car must drive through next (null once finished).</summary>
    public RaceCheckpoint NextCheckpoint(SimpleCarController car)
    {
        if (checkpoints.Count == 0) return null;
        Progress p = Get(car);
        return p.finished ? null : checkpoints[p.next];
    }

    /// <summary>Current lap, 1-based (Laps once finished).</summary>
    public int CurrentLap(SimpleCarController car) => Mathf.Min(Get(car).lap + 1, laps);

    public bool HasFinished(SimpleCarController car) => Get(car).finished;

    /// <summary>
    /// How far along the race a car is: higher = further ahead. Used to sort cars into
    /// 1st / 2nd / 3rd: checkpoints passed count most, then distance to the next checkpoint.
    /// </summary>
    public float RaceProgress(SimpleCarController car)
    {
        Progress p = Get(car);
        if (p.finished) return float.MaxValue;
        if (checkpoints.Count == 0) return 0f;
        int passed = p.lap * checkpoints.Count + p.next;
        float toNext = Vector3.Distance(car.transform.position, checkpoints[p.next].transform.position);
        return passed * 100000f - toNext;
    }
}
