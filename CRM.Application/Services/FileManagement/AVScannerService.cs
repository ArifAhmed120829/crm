using CRM.Application.Services.FileManagement.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using nClam;

namespace CRM.Application.Services.FileManagement;

public class AVScannerService : IAVScannerService
{
    private readonly IConfiguration _configuration;
    private readonly IStorageService _storageService;
    private readonly ILogger<AVScannerService> _logger;

    public AVScannerService(
        IConfiguration configuration,
        IStorageService storageService,
        ILogger<AVScannerService> logger)
    {
        _configuration = configuration;
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<ScanResult> ScanFileAsync(string storedFileName)
    {
        try
        {
            // Get nClam configuration
            var clamHost = _configuration["FileManagement:ClamAV:Host"] ?? "localhost";
            var clamPort = int.Parse(_configuration["FileManagement:ClamAV:Port"] ?? "3310");

            _logger.LogInformation("Scanning file {FileName} using ClamAV at {Host}:{Port}", 
                storedFileName, clamHost, clamPort);

            // Create ClamAV client
            var clam = new ClamClient(clamHost, clamPort);

            // Ping to check if ClamAV is available
            var pingResult = await clam.PingAsync();
            if (!pingResult)
            {
                _logger.LogError("ClamAV service is not available at {Host}:{Port}", clamHost, clamPort);
                return ScanResult.Error;
            }

            // Retrieve file from storage
            var fileContent = await _storageService.RetrieveFileAsync(storedFileName);

            // Scan the file
            var scanResult = await clam.SendAndScanFileAsync(fileContent);

            switch (scanResult.Result)
            {
                case ClamScanResults.Clean:
                    _logger.LogInformation("File {FileName} scan result: Clean", storedFileName);
                    return ScanResult.Clean;

                case ClamScanResults.VirusDetected:
                    _logger.LogWarning("File {FileName} scan result: Infected - {VirusName}", 
                        storedFileName, scanResult.InfectedFiles?.FirstOrDefault()?.VirusName ?? "Unknown");
                    return ScanResult.Infected;

                case ClamScanResults.Error:
                    _logger.LogError("File {FileName} scan result: Error - {RawResult}", 
                        storedFileName, scanResult.RawResult);
                    return ScanResult.Error;

                default:
                    _logger.LogWarning("File {FileName} scan result: Unknown - {RawResult}", 
                        storedFileName, scanResult.RawResult);
                    return ScanResult.Error;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scanning file {FileName}", storedFileName);
            return ScanResult.Error;
        }
    }
}
