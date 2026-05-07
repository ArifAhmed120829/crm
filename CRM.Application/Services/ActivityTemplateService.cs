using CRM.Core.Models;
using CRM.DataAccess.Data;

namespace CRM.Application.Services
{
    public class ActivityTemplateService
    {
        private readonly AppDbContext _context;

        public ActivityTemplateService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Creates default activity templates for a new product
        /// </summary>
        public async Task CreateDefaultTemplatesForProduct(Guid productId, Guid companyId)
        {
            var templates = new List<object>();

            // 1. MEDDIC TEMPLATES
            templates.AddRange(new[]
            {
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Metrics",
                    SubCategory = "What are the key metrics?",
                    SortOrder = 0,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Economic Buyer",
                    SubCategory = "Who has the budget authority?",
                    SortOrder = 1,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Decision Criteria",
                    SubCategory = "What are the decision criteria?",
                    SortOrder = 2,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Decision Process",
                    SubCategory = "What is the decision process?",
                    SortOrder = 3,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Identify Pain",
                    SubCategory = "What is the pain point?",
                    SortOrder = 4,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductMeddicTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Champion",
                    SubCategory = "Who is the internal champion?",
                    SortOrder = 5,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                }
            });

            // 2. WHY QUESTION TEMPLATES
            templates.AddRange(new[]
            {
                new ProductWhyQuestionTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Budget",
                    SubCategory = "Why is budget allocated?",
                    SortOrder = 0,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductWhyQuestionTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "When",
                    SubCategory = "When is the timeline?",
                    SortOrder = 1,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductWhyQuestionTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Why Pain",
                    SubCategory = "Why does this pain exist?",
                    SortOrder = 2,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductWhyQuestionTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Incentive Champion",
                    SubCategory = "Why is the champion motivated?",
                    SortOrder = 3,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                }
            });

            // 3. BANT TEMPLATES
            templates.AddRange(new[]
            {
                new ProductBantTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Budget",
                    SubCategory = "Is budget available?",
                    SortOrder = 0,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductBantTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Authority",
                    SubCategory = "Who has decision authority?",
                    SortOrder = 1,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductBantTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Need",
                    SubCategory = "What is the business need?",
                    SortOrder = 2,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductBantTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Timeline",
                    SubCategory = "What is the timeline?",
                    SortOrder = 3,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                }
            });

            // 4. ANUM TEMPLATES
            templates.AddRange(new[]
            {
                new ProductAnumTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Authority",
                    SubCategory = "Who has authority?",
                    SortOrder = 0,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductAnumTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Need",
                    SubCategory = "What is the need?",
                    SortOrder = 1,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductAnumTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Urgency",
                    SubCategory = "How urgent is it?",
                    SortOrder = 2,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductAnumTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Money",
                    SubCategory = "Is budget allocated?",
                    SortOrder = 3,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                }
            });

            // 5. SPIN SELLING TEMPLATES
            templates.AddRange(new[]
            {
                new ProductSpinSellingTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Situation",
                    SubCategory = "What is the current situation?",
                    SortOrder = 0,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductSpinSellingTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Problem",
                    SubCategory = "What problems exist?",
                    SortOrder = 1,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductSpinSellingTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Implication",
                    SubCategory = "What are the implications?",
                    SortOrder = 2,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                },
                new ProductSpinSellingTemplate
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    CompanyId = companyId,
                    Category = "Need-Payoff",
                    SubCategory = "What is the payoff?",
                    SortOrder = 3,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                }
            });

            // Add all templates to context
            foreach (var template in templates)
            {
                if (template is ProductMeddicTemplate meddic)
                    _context.ProductMeddicTemplates.Add(meddic);
                else if (template is ProductWhyQuestionTemplate why)
                    _context.ProductWhyQuestionTemplates.Add(why);
                else if (template is ProductBantTemplate bant)
                    _context.ProductBantTemplates.Add(bant);
                else if (template is ProductAnumTemplate anum)
                    _context.ProductAnumTemplates.Add(anum);
                else if (template is ProductSpinSellingTemplate spin)
                    _context.ProductSpinSellingTemplates.Add(spin);
            }

            await _context.SaveChangesAsync();
        }
    }
}
