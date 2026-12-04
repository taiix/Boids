using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// Base class for every task in the game. A <see cref="TaskStation"/> starts it via
    /// <see cref="Begin"/>; the task calls <see cref="CompleteTask"/> when finished, which counts
    /// it toward opening the exit (via <see cref="MatchManager"/>) and
    /// raises <see cref="Completed"/>.
    ///
    /// To add a new task: subclass this, implement <see cref="Begin"/>, call CompleteTask() on
    /// success, and drop a TaskStation in the scene pointing at it.
    /// </summary>
    public abstract class TaskBase : MonoBehaviour
    {
        /// <summary>True while the task is being worked on (started, not yet finished/abandoned).</summary>
        public bool IsActive { get; protected set; }

        /// <summary>True once completed — a one-time task, so its station won't offer it again.</summary>
        public bool Consumed { get; protected set; }

        /// <summary>Raised when the task is completed successfully.</summary>
        public event System.Action<TaskBase> Completed;

        /// <summary>Called by a TaskStation when a player interacts to start the task.</summary>
        public abstract void Begin(TaskInteractor interactor);

        /// <summary>Subclasses call this on successful completion.</summary>
        protected void CompleteTask()
        {
            if (!IsActive) return;
            IsActive = false;
            Consumed = true;

            // Counts toward the tasks that open the exit (server-authoritative / offline-safe inside MatchManager).
            if (MatchManager.Instance != null)
                MatchManager.Instance.TaskCompleted(transform.position, "Task");

            Debug.Log($"[Task] '{name}' completed");
            Completed?.Invoke(this);
        }
    }
}
