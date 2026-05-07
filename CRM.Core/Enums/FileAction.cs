namespace CRM.Core.Enums
{
    /// <summary>
    /// Defines the types of file operations that can be logged
    /// </summary>
    public enum FileAction
    {
        Upload = 1,
        Download = 2,
        View = 3,
        Rename = 4,
        Delete = 5,
        Share = 6,
        RevokeShare = 7,
        AddContributor = 8,
        RemoveContributor = 9,
        GrantPermission = 10,
        RevokePermission = 11,
        Quarantine = 12
    }
}
