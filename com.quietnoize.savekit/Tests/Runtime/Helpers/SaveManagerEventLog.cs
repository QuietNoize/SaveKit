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
            SaveManager.OnSaveStarted += OnSaveStarted;
            SaveManager.OnSaveCompleted += OnSaveCompleted;
            SaveManager.OnSaveSucceeded += OnSaveSucceeded;
            SaveManager.OnSaveFailed += OnSaveFailed;

            SaveManager.OnLoadStarted += OnLoadStarted;
            SaveManager.OnLoadCompleted += OnLoadCompleted;
            SaveManager.OnLoadSucceeded += OnLoadSucceeded;
            SaveManager.OnLoadFailed += OnLoadFailed;

            SaveManager.OnDeleteStarted += OnDeleteStarted;
            SaveManager.OnDeleteCompleted += OnDeleteCompleted;
            SaveManager.OnDeleteSucceeded += OnDeleteSucceeded;
            SaveManager.OnDeleteFailed += OnDeleteFailed;

            SaveManager.OnGetAllSavesFromDirectoryStarted += OnSnapshotsStarted;
            SaveManager.OnGetAllSavesFromDirectoryCompleted += OnSnapshotsCompleted;
            SaveManager.OnGetAllSavesFromDirectorySucceeded += OnSnapshotsSucceeded;
            SaveManager.OnGetAllSavesFromDirectoryFailed += OnSnapshotsFailed;

            SaveManager.OnVersionMismatch += OnVersionMismatch;
        }

        public void Dispose()
        {
            SaveManager.OnSaveStarted -= OnSaveStarted;
            SaveManager.OnSaveCompleted -= OnSaveCompleted;
            SaveManager.OnSaveSucceeded -= OnSaveSucceeded;
            SaveManager.OnSaveFailed -= OnSaveFailed;

            SaveManager.OnLoadStarted -= OnLoadStarted;
            SaveManager.OnLoadCompleted -= OnLoadCompleted;
            SaveManager.OnLoadSucceeded -= OnLoadSucceeded;
            SaveManager.OnLoadFailed -= OnLoadFailed;

            SaveManager.OnDeleteStarted -= OnDeleteStarted;
            SaveManager.OnDeleteCompleted -= OnDeleteCompleted;
            SaveManager.OnDeleteSucceeded -= OnDeleteSucceeded;
            SaveManager.OnDeleteFailed -= OnDeleteFailed;

            SaveManager.OnGetAllSavesFromDirectoryStarted -= OnSnapshotsStarted;
            SaveManager.OnGetAllSavesFromDirectoryCompleted -= OnSnapshotsCompleted;
            SaveManager.OnGetAllSavesFromDirectorySucceeded -= OnSnapshotsSucceeded;
            SaveManager.OnGetAllSavesFromDirectoryFailed -= OnSnapshotsFailed;

            SaveManager.OnVersionMismatch -= OnVersionMismatch;
        }

        private void OnSaveStarted() => SaveStarted++;
        private void OnSaveCompleted() => SaveCompleted++;
        private void OnSaveSucceeded() => SaveSucceeded++;

        private void OnSaveFailed(Exception exception)
        {
            SaveFailed++;
            LastSaveFailure = exception;
        }

        private void OnLoadStarted() => LoadStarted++;
        private void OnLoadCompleted() => LoadCompleted++;
        private void OnLoadSucceeded() => LoadSucceeded++;

        private void OnLoadFailed(Exception exception)
        {
            LoadFailed++;
            LastLoadFailure = exception;
        }

        private void OnDeleteStarted() => DeleteStarted++;
        private void OnDeleteCompleted() => DeleteCompleted++;
        private void OnDeleteSucceeded() => DeleteSucceeded++;

        private void OnDeleteFailed(Exception exception)
        {
            DeleteFailed++;
            LastDeleteFailure = exception;
        }

        private void OnSnapshotsStarted() => SnapshotsStarted++;
        private void OnSnapshotsCompleted() => SnapshotsCompleted++;
        private void OnSnapshotsSucceeded() => SnapshotsSucceeded++;

        private void OnSnapshotsFailed(Exception exception)
        {
            SnapshotsFailed++;
            LastSnapshotsFailure = exception;
        }

        private void OnVersionMismatch(string savedVersion, string currentVersion)
        {
            VersionMismatches++;
            MismatchSavedVersion = savedVersion;
            MismatchCurrentVersion = currentVersion;
        }
    }
}
