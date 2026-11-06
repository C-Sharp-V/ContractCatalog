# Contracts

Code contract files packed into the catalog when it is built, one per assembly and version:

```
Contracts/<assembly name>/<assembly version>/contracts.json
```

Each file uses the code contract file format version 2.0, or 2.1 if it has type invariants, and the version directory name is the assembly version with four parts, in canonical form. See the Packer section of the [specification](../../Doc/ContractCatalog-Specification.md). Files other than `contracts.json`, such as this one, are ignored by the packer.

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

The properties and indexers below cover the same cases for the contracts of accessors. The analyzer tests declare each of them with both a `get` and a `set` accessor, whatever their contract.

| Property | Contract | Case tested |
| -------- | -------- | ----------- |
| `Holder.Value` | Getter `NoThrow`, setter not `NoThrow` | The contract of the accessor that is called, not of the other one. |
| `Holder.ReadOnly` | Getter `NoThrow`, no setter contract | An accessor without a contract, although its property has one. |
| `Holder[int]` | Getter `NoThrow`, with a precondition that throws `ArgumentOutOfRangeException`, setter `NoThrow` | An indexer, `Item(System.Int32)`, whose getter can throw only the exception of its precondition. |
| `HolderInheriting.Value` | `InheritDoc` naming `Holder.Value` | An inherited contract found by name. |
| `HolderInheriting.Run` | `InheritDoc` naming `Target.Run()` | An inherited contract named by a property but found only as a method, which a property cannot inherit. |
| `HolderCycle.First` and `HolderCycle.Second` | Each one has an `InheritDoc` naming the other | A cycle of inherited contracts. |
| `IHolder.Value` | Getter and setter `NoThrow` | The interface member whose contract `HolderImplementer.Value` inherits. |
| `HolderImplementer.Value` | Empty `InheritDoc` | An inherited contract found in an implemented interface, `IHolder`, that also declares a `Count` property with no contract. |
| `HolderImplementer.Other` | Empty `InheritDoc` | An inherited contract that cannot be found: `Other` overrides nothing and implements no interface member, although its type implements `IHolder`. |
| `HolderBase.Value` | Getter and setter `NoThrow` | The base member whose contract `HolderDerived.Value` inherits. |
| `HolderDerived.Value` | Empty `InheritDoc` | An inherited contract found in the overridden property of a base class. |

The types below have invariants and no method or property contract. The catalog returns only the invariants declared for a type: the client combines them with those of its base types and of the interfaces it implements. The analyzer tests declare `Count` and `Capacity` as `int` properties, `Bounded` as a class that implements `IBounded`, and `BoundedDerived` as a class derived from `Bounded`.

| Type | Invariants | Case tested |
| ---- | ---------- | ----------- |
| `IBounded` | `Capacity > 0` | The interface whose invariants hold for `Bounded` and `BoundedDerived`. |
| `Bounded` | `Count >= 0` and `Count <= Capacity`, in that order | A type with several invariants, one of them on two properties, that also gets the invariants of an implemented interface. |
| `BoundedDerived` | `Count < 10` | A type that also gets the invariants of its base class and, through it, of an interface. |

Every other type has no invariant.

The name was chosen so that it cannot match a real assembly. Do not remove this file or change its contracts without updating the tests that depend on it.
