namespace CRM.Application.Services.FileManagement.Interfaces;

public interface IAVScannerService
{
    Task<ScanResult> ScanFileAsync(string storedFileName);
}

public enum ScanResult
{
    Clean,
    Infected,
    Error
}
