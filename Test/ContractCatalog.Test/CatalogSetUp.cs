namespace CSharpV.Contracts.Catalog.Test;

using System.Reflection;
using NUnit.Framework;

// The test resources are installed before any test runs, and the original assembly is restored at the end.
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
