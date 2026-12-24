namespace QuietNoize.SaveKit.Tests
{
    using System;

    /// <summary>
    /// Counts the SaveManager events raised while it is alive.
    /// Always dispose it, otherwise the subscriptions leak into the next test.
    /// </summary>
    internal sealed class SaveManagerEventLog : IDisposable
    {
        public int SaveStarted, SaveCompleted, SaveSucceeded, SaveFailed;
        public int LoadStarted, LoadCompleted, LoadSucceeded, LoadFailed;
        public int DeleteStarted, DeleteCompleted, DeleteSucceeded, DeleteFailed;
        public int SnapshotsStarted, SnapshotsCompleted, SnapshotsSucceeded, SnapshotsFailed;

        public int VersionMismatches;
        public string MismatchSavedVersion;
        public string MismatchCurrentVersion;

        public Exception LastSaveFailure;
        public Exception LastLoadFailure;
        public Exception LastDeleteFailure;
        public Exception LastSnapshotsFailure;

        public SaveManagerEventLog()
        {
            SaveManager.OnOperationStarted += OnOperationStarted;
            SaveManager.OnOperationCompleted += OnOperationCompleted;
            SaveManager.OnVersionMismatch += OnVersionMismatch;
        }

        public void Dispose()
        {
            SaveManager.OnOperationStarted -= OnOperationStarted;
            SaveManager.OnOperationCompleted -= OnOperationCompleted;
            SaveManager.OnVersionMismatch -= OnVersionMismatch;
        }

        private void OnOperationStarted(SaveOperation operation)
        {
            switch (operation)
            {
                case SaveOperation.Save:
                    SaveStarted++;
                    break;
                case SaveOperation.Load:
                    LoadStarted++;
                    break;
                case SaveOperation.Delete:
                    DeleteStarted++;
                    break;
                case SaveOperation.GetAllSavesFromDirectory:
                    SnapshotsStarted++;
                    break;
            }
        }

        private void OnOperationCompleted(SaveOperation operation, Exception exception)
        {
            switch (operation)
            {
                case SaveOperation.Save:
                    SaveCompleted++;
                    if (exception == null)
                        SaveSucceeded++;
                    else
                    {
                        SaveFailed++;
                        LastSaveFailure = exception;
                    }
                    break;
                case SaveOperation.Load:
                    LoadCompleted++;
                    if (exception == null)
                        LoadSucceeded++;
                    else
                    {
                        LoadFailed++;
                        LastLoadFailure = exception;
                    }
                    break;
                case SaveOperation.Delete:
                    DeleteCompleted++;
                    if (exception == null)
                        DeleteSucceeded++;
                    else
                    {
                        DeleteFailed++;
                        LastDeleteFailure = exception;
                    }
                    break;
                case SaveOperation.GetAllSavesFromDirectory:
                    SnapshotsCompleted++;
                    if (exception == null)
                        SnapshotsSucceeded++;
                    else
                    {
                        SnapshotsFailed++;
                        LastSnapshotsFailure = exception;
                    }
                    break;
            }
        }

        private void OnVersionMismatch(string savedVersion, string currentVersion)
        {
            VersionMismatches++;
            MismatchSavedVersion = savedVersion;
            MismatchCurrentVersion = currentVersion;
        }
    }
}
