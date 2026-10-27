namespace CSharpV.Contracts.Catalog.Test;

using System.Reflection;
using NUnit.Framework;

// The catalog reads the list of resources once per process, so the test resources are installed before any test runs.
[SetUpFixture]
internal class CatalogSetUp
{
    public static Assembly OriginalResourceAssembly { get; private set; } = Sample.ResourceAssembly;

    [OneTimeSetUp]
    public void SetUp()
    {
        OriginalResourceAssembly = ContractCatalog.ResourceAssembly;
        ContractCatalog.ResourceAssembly = Sample.ResourceAssembly;
    }

    [OneTimeTearDown]
    public void TearDown()
        => ContractCatalog.ResourceAssembly = OriginalResourceAssembly;
}
