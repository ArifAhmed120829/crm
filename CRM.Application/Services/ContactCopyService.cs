using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for copying contact persons between entities (Lead, Deal, Account)
    /// Implements the Snapshot Model pattern where each entity owns independent copies of contacts
    /// </summary>
    public class ContactCopyService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ContactCopyService> _logger;

        public ContactCopyService(AppDbContext context, ILogger<ContactCopyService> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Copies all non-deleted contacts from a Lead to a Deal
        /// </summary>
        /// <param name="leadId">Source Lead ID</param>
        /// <param name="dealId">Target Deal ID</param>
        /// <returns>List of newly created contact IDs</returns>
        public async Task<List<Guid>> CopyLeadContactsToDealAsync(Guid leadId, Guid dealId)
        {
            try
            {
                // Verify Lead exists
                var leadExists = await _context.Leads.AnyAsync(l => l.Id == leadId && !l.IsDeleted);
                if (!leadExists)
                {
                    _logger.LogError("Lead with ID {LeadId} not found or is deleted", leadId);
                    throw new InvalidOperationException($"Lead with ID {leadId} not found or is deleted");
                }

                // Verify Deal exists
                var dealExists = await _context.Deals.AnyAsync(d => d.Id == dealId && !d.IsDeleted);
                if (!dealExists)
                {
                    _logger.LogError("Deal with ID {DealId} not found or is deleted", dealId);
                    throw new InvalidOperationException($"Deal with ID {dealId} not found or is deleted");
                }

                // Get all non-deleted contacts from Lead
                var leadContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == EntityType.Lead && cp.EntityId == leadId && !cp.IsDeleted)
                    .ToListAsync();

                if (!leadContacts.Any())
                {
                    _logger.LogInformation("No contacts found for Lead {LeadId}", leadId);
                    return new List<Guid>();
                }

                // Copy contacts to Deal
                var copiedContactIds = await CopyContactsAsync(leadContacts, EntityType.Deal, dealId);

                _logger.LogInformation("Copied {Count} contacts from Lead {LeadId} to Deal {DealId}", 
                    copiedContactIds.Count, leadId, dealId);

                return copiedContactIds;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error copying contacts from Lead {LeadId} to Deal {DealId}", leadId, dealId);
                throw;
            }
        }

        /// <summary>
        /// Copies all non-deleted contacts from a Deal to an Account
        /// </summary>
        /// <param name="dealId">Source Deal ID</param>
        /// <param name="accountId">Target Account ID</param>
        /// <returns>List of newly created contact IDs</returns>
        public async Task<List<Guid>> CopyDealContactsToAccountAsync(Guid dealId, Guid accountId)
        {
            try
            {
                // Verify Deal exists
                var dealExists = await _context.Deals.AnyAsync(d => d.Id == dealId && !d.IsDeleted);
                if (!dealExists)
                {
                    _logger.LogError("Deal with ID {DealId} not found or is deleted", dealId);
                    throw new InvalidOperationException($"Deal with ID {dealId} not found or is deleted");
                }

                // Verify Account exists
                var accountExists = await _context.Accounts.AnyAsync(a => a.Id == accountId && !a.IsDeleted);
                if (!accountExists)
                {
                    _logger.LogError("Account with ID {AccountId} not found or is deleted", accountId);
                    throw new InvalidOperationException($"Account with ID {accountId} not found or is deleted");
                }

                // Get all non-deleted contacts from Deal
                var dealContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == EntityType.Deal && cp.EntityId == dealId && !cp.IsDeleted)
                    .ToListAsync();

                if (!dealContacts.Any())
                {
                    _logger.LogInformation("No contacts found for Deal {DealId}", dealId);
                    return new List<Guid>();
                }

                // Copy contacts to Account
                var copiedContactIds = await CopyContactsAsync(dealContacts, EntityType.Account, accountId);

                _logger.LogInformation("Copied {Count} contacts from Deal {DealId} to Account {AccountId}", 
                    copiedContactIds.Count, dealId, accountId);

                return copiedContactIds;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error copying contacts from Deal {DealId} to Account {AccountId}", dealId, accountId);
                throw;
            }
        }

        /// <summary>
        /// Generic method to copy contacts from source list to a target entity
        /// Creates new independent ContactPerson records
        /// </summary>
        /// <param name="sourceContacts">List of source contacts to copy</param>
        /// <param name="targetEntityType">Target entity type (Lead, Deal, or Account)</param>
        /// <param name="targetEntityId">Target entity ID</param>
        /// <returns>List of newly created contact IDs</returns>
        private async Task<List<Guid>> CopyContactsAsync(
            List<ContactPerson> sourceContacts, 
            EntityType targetEntityType, 
            Guid targetEntityId)
        {
            var copiedContactIds = new List<Guid>();

            foreach (var sourceContact in sourceContacts)
            {
                var newContact = new ContactPerson
                {
                    Id = Guid.NewGuid(),
                    EntityType = targetEntityType,
                    EntityId = targetEntityId,
                    Name = sourceContact.Name,
                    Designation = sourceContact.Designation,
                    Email = sourceContact.Email,
                    Phone = sourceContact.Phone,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateDeleted = null
                };

                _context.ContactPersons.Add(newContact);
                copiedContactIds.Add(newContact.Id);
            }

            await _context.SaveChangesAsync();

            return copiedContactIds;
        }
    }
}
