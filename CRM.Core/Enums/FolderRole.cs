namespace CRM.Core.Enums
{
    /// <summary>
    /// Defines the role of a folder member
    /// </summary>
    public enum FolderRole
    {
        /// <summary>
        /// Can upload, rename, and delete files
        /// </summary>
        Contributor_Edit = 1,

        /// <summary>
        /// Read-only access, can view and download files only
        /// </summary>
        Contributor_View = 2
    }
}
