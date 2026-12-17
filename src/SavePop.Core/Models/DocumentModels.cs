namespace SavePop.Core.Models;

public enum OfficeAppKind
{
    Unknown = 0,
    Word = 1,
    Excel = 2,
    PowerPoint = 3,
    WpsWriter = 4,
    WpsSpreadsheets = 5,
    WpsPresentation = 6,
    EdgePdf = 7
}

public enum DocumentQueryStatus
{
    Ok = 0,
    UnsupportedWindow = 1,
    NoDocument = 2,
    ComBusy = 3,
    Error = 4
}

public sealed record DocumentSnapshot(
    OfficeAppKind AppKind,
    nint TopLevelWindowHandle,
    string DocumentIdentity,
    string Name,
    string DirectoryPath,
    string FullName,
    bool IsSaved,
    bool IsBackgroundSaving,
    bool IsLocalFile,
    bool IsReadOnly,
    DateTimeOffset CapturedAtUtc,
    bool HasActiveSelection = false)
{
    public bool HasLocalPath => IsLocalFile && !string.IsNullOrWhiteSpace(FullName);
}

public sealed record DocumentQueryResult(
    DocumentQueryStatus Status,
    DocumentSnapshot? Snapshot = null,
    string? ErrorMessage = null)
{
    public static DocumentQueryResult Ok(DocumentSnapshot snapshot) =>
        new(DocumentQueryStatus.Ok, snapshot);

    public static DocumentQueryResult Unsupported() =>
        new(DocumentQueryStatus.UnsupportedWindow);

    public static DocumentQueryResult NoDocument(string? message = null) =>
        new(DocumentQueryStatus.NoDocument, null, message);

    public static DocumentQueryResult ComBusy(string? message = null) =>
        new(DocumentQueryStatus.ComBusy, null, message);

    public static DocumentQueryResult Error(string message) =>
        new(DocumentQueryStatus.Error, null, message);
}

public enum ClipboardCopyStatus
{
    Success = 0,
    Busy = 1,
    FileNotFound = 2,
    FileUnreadable = 3,
    InvalidPath = 4,
    Error = 5,
    SkippedSelection = 6
}

public sealed record ClipboardCopyResult(
    ClipboardCopyStatus Status,
    string Message)
{
    public bool IsSuccess => Status == ClipboardCopyStatus.Success;
}
