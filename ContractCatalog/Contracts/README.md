# Contracts

Code contract files packed into the catalog when it is built, one per assembly and version:

```
Contracts/<assembly name>/<assembly version>/contracts.json
```

Each file uses the code contract file format version 1.0, and the version directory name is the assembly version with four parts, in canonical form. See the Packer section of the [specification](../../Doc/ContractCatalog-Specification.md). Files other than `contracts.json`, such as this one, are ignored by the packer.

## Test assembly `fake0123456789`

`fake0123456789/1.0.0.0/contracts.json` describes no real assembly. It is written by hand, not produced by adpt, and gives clients of the catalog contracts to test cases that the contracts of real libraries don't contain. The C#V analyzer tests compile an assembly with this name and version from source, declaring the types and methods below, and check how the analyzer follows these contracts.

All the types are in the `Fake0123456789` namespace.

| Method | Contract | Case tested |
| ------ | -------- | ----------- |
| `Target.Run()` | `NoThrow`, no precondition | A method that throws nothing. |
| `Inheriting.Run()` | `InheritDoc` naming `Target.Run()` | An inherited contract found by name. |
| `Cycle.First()` and `Cycle.Second()` | Each one has an `InheritDoc` naming the other | A cycle of inherited contracts, which the specification allows and the client must detect. |
| `Throwing.Run(int)` | `NoThrow`, with a precondition that throws `Fake0123456789.MissingException` | An exception type that the assembly doesn't declare, so that the client cannot resolve it. |
| `ITwo.Second()` | `NoThrow`, no precondition | The interface member whose contract `Implementer.Second()` inherits. |
| `Implementer.Second()` | Empty `InheritDoc` | An inherited contract found in an implemented interface, `ITwo`, that also declares a `First()` method. |
| `Implementer.Other()` | Empty `InheritDoc` | An inherited contract that cannot be found: `Other()` overrides nothing and implements no interface member, although its type implements `ITwo`. |

The name was chosen so that it cannot match a real assembly. Do not remove this file or change its contracts without updating the tests that depend on it.
