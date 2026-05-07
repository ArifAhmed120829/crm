# CRM Test Suite

Comprehensive test suite for the CRM Application covering Controllers, Repositories, Integration tests, and JavaScript unit tests.

## 📁 Project Structure

```
CRM.Tests/
├── Controllers/          # Controller unit tests
│   └── LeadControllerTests.cs
├── Repositories/         # Repository/Data access tests
│   └── LeadRepositoryTests.cs
├── Integration/          # Integration tests
│   └── LeadIntegrationTests.cs
├── JavaScript/           # JavaScript unit tests
│   └── LeadFormTests.js
└── Helpers/             # Test helpers and utilities
```

## 🎯 Test Coverage

### 1. Controller Tests (`LeadControllerTests.cs`)
Tests the business logic in `LeadController`:

- ✅ **Create Tests**
  - Valid lead creation
  - Missing product validation
  - Multiple contacts handling

- ✅ **Update Tests**
  - Document preservation (bug fix validation)
  - Document removal
  - Valid lead updates

- ✅ **Delete Tests**
  - Soft delete functionality
  - Non-existent lead handling

- ✅ **GetLeads Tests**
  - Active leads filtering
  - Deleted leads exclusion

### 2. Repository Tests (`LeadRepositoryTests.cs`)
Tests data access layer:

- ✅ CRUD operations
- ✅ Relationship loading (ContactPersons, LeadProducts)
- ✅ Database persistence

### 3. Integration Tests (`LeadIntegrationTests.cs`)
Tests full HTTP request/response cycle:

- ✅ GET /Lead/GetLeads
- ✅ POST /Lead/Create
- ✅ PUT /Lead/Update (with document preservation)
- ✅ DELETE /Lead/Delete

### 4. JavaScript Tests (`LeadFormTests.js`)
Tests client-side logic:

- ✅ Product validation
- ✅ FormData population
- ✅ Document preservation logic
- ✅ Contact person array handling
- ✅ Checkbox handling

## 🚀 Running the Tests

### C# Tests (xUnit)

```bash
# Run all tests
dotnet test crm/CRM.Tests/CRM.Tests.csproj

# Run with detailed output
dotnet test crm/CRM.Tests/CRM.Tests.csproj --logger "console;verbosity=detailed"

# Run specific test class
dotnet test --filter "FullyQualifiedName~LeadControllerTests"

# Run specific test method
dotnet test --filter "FullyQualifiedName~Create_ValidLead_ReturnsSuccess"

# Generate code coverage report
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover
```

### JavaScript Tests (Jest)

```bash
# Setup (first time only)
cd crm/CRM.Tests/JavaScript
npm init -y
npm install --save-dev jest @testing-library/dom jquery

# Add to package.json:
# "scripts": { "test": "jest" }

# Run tests
npm test

# Run with coverage
npm test -- --coverage

# Run in watch mode
npm test -- --watch
```

## 📊 Test Results

### Expected Output

```
Test run for CRM.Tests.dll (.NET 9.0)
Microsoft (R) Test Execution Command Line Tool Version 17.x.x

Starting test execution, please wait...
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    15, Skipped:     0, Total:    15
```

## 🔍 Key Test Scenarios

### Critical Bug Fix Tests

#### 1. Document Preservation Test
```csharp
[Fact]
public async Task Update_WithoutNewDocument_PreservesExistingDocument()
```
**What it tests:** The bug where documents were being deleted when editing a lead without uploading a new document.

**Why it's important:** This was a critical data loss bug that we fixed.

#### 2. Product Validation Test
```javascript
test('should validate product selection before submission')
```
**What it tests:** Ensures users can't submit a lead without selecting a product.

**Why it's important:** Prevents NULL product data in the database.

#### 3. Contact Array Handling Test
```csharp
[Fact]
public async Task Create_WithMultipleContacts_SavesAllContacts()
```
**What it tests:** Multiple contact persons are properly saved as arrays.

**Why it's important:** Validates the fix for contact data loss.

## 🛠️ Test Utilities

### InMemory Database
Tests use Entity Framework's InMemory database provider for fast, isolated testing:

```csharp
var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
    .Options;
```

### Mocking with Moq
Repository and environment dependencies are mocked:

```csharp
_mockLeadRepository = new Mock<ILeadRepository>();
_mockEnvironment = new Mock<IWebHostEnvironment>();
```

## 📈 Continuous Integration

### GitHub Actions Example

```yaml
name: Run Tests

on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v2
      - name: Setup .NET
        uses: actions/setup-dotnet@v1
        with:
          dotnet-version: '9.0.x'
      - name: Restore dependencies
        run: dotnet restore
      - name: Build
        run: dotnet build --no-restore
      - name: Test
        run: dotnet test --no-build --verbosity normal
```

## 🐛 Debugging Tests

### Visual Studio
1. Open Test Explorer (Test > Test Explorer)
2. Right-click test → Debug
3. Set breakpoints in test or source code

### VS Code
1. Install C# extension
2. Set breakpoints
3. Run: Debug Test (CodeLens)

### Command Line
```bash
# Run with debugger attached
dotnet test --logger "console;verbosity=detailed" --diag:log.txt
```

## 📝 Writing New Tests

### Controller Test Template
```csharp
[Fact]
public async Task MethodName_Scenario_ExpectedResult()
{
    // Arrange
    var dto = new CreateLeadDto { /* ... */ };
    
    // Act
    var result = await _controller.MethodName(dto);
    
    // Assert
    Assert.NotNull(result);
    // More assertions...
}
```

### Integration Test Template
```csharp
[Fact]
public async Task Endpoint_Scenario_ExpectedResult()
{
    // Arrange
    var formData = new MultipartFormDataContent { /* ... */ };
    
    // Act
    var response = await _client.PostAsync("/endpoint", formData);
    
    // Assert
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
}
```

## 🎓 Best Practices

1. **AAA Pattern**: Arrange, Act, Assert
2. **One assertion per test** (when possible)
3. **Descriptive test names**: `MethodName_Scenario_ExpectedResult`
4. **Independent tests**: Each test should be isolated
5. **Fast tests**: Use InMemory database, avoid external dependencies
6. **Clean up**: Implement `IDisposable` for resource cleanup

## 📚 Resources

- [xUnit Documentation](https://xunit.net/)
- [Moq Documentation](https://github.com/moq/moq4)
- [Jest Documentation](https://jestjs.io/)
- [EF Core Testing](https://docs.microsoft.com/en-us/ef/core/testing/)

## 🤝 Contributing

When adding new features:
1. Write tests first (TDD)
2. Ensure all tests pass
3. Maintain >80% code coverage
4. Update this README if needed

## ✅ Test Checklist

Before committing:
- [ ] All tests pass
- [ ] New features have tests
- [ ] Bug fixes have regression tests
- [ ] Code coverage maintained
- [ ] No skipped tests without reason
