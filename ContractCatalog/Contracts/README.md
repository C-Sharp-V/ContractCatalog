# Contracts

Code contract files packed into the catalog when it is built, one per assembly and version:

```
Contracts/<assembly name>/<assembly version>/contracts.json
```

Each file uses the code contract file format version 3.0, and the version directory name is the assembly version with four parts, in canonical form. See the Packer section of the [specification](../../Doc/ContractCatalog-Specification.md). Files other than `contracts.json`, such as this one, are ignored by the packer.

## Contracts written by hand

adpt writes the contracts of the .NET libraries from their documentation. The contracts below are written by hand, because the documentation states the condition in a form that no pattern matches, or not at all. The `Source` member of their conditions is `Manual`, so that adpt keeps them when it updates a file.

| Member | Condition |
| ------ | --------- |
| `System.Diagnostics.Stopwatch.Elapsed` | Postcondition `result >= System.TimeSpan.Zero` |
| `System.Threading.Thread.Sleep(int)` | Precondition `millisecondsTimeout >= -1` |
| `System.Threading.Thread.Sleep(TimeSpan)` | Precondition on `timeout.TotalMilliseconds`, from -1 to `int.MaxValue` |
| `System.Threading.Tasks.Task.Delay(int)`, with or without a cancellation token | Precondition `millisecondsDelay >= -1` |
| `System.Threading.Tasks.Task.Delay(TimeSpan)`, with or without a cancellation token | Precondition on `delay.TotalMilliseconds`, from -1 to 4294967294 |
| All the methods of `System.Math` and `System.MathF` that take `double` or `float`, except those listed below | Postconditions on NaN and on the range of the result, and preconditions for `Clamp`, `Round` with a mode and `Sign` |
| `System.Math.Abs` of a signed integer, `BigMul(int, int)`, `BigMul(uint, uint)`, and `Clamp`, `DivRem`, `Max`, `Min` and `Sign` of integers | Postconditions, and preconditions for `Abs` and `DivRem` |
| `System.Math.Clamp(decimal, decimal, decimal)` | Postconditions |

### `System.Math` and `System.MathF`

These contracts follow three rules:
+ A precondition only prevents an exception. `Math.Sqrt(-1)` is NaN, and has no precondition.
+ The postconditions describe NaN, and give the range of the result when it is known. The result can be infinite.
+ A postcondition is true for the C# code itself: its text, compiled and run after the call, gives `true`. The tests of CawdTranslation check it with the methods of .NET.

These methods have no condition, or only preconditions:
+ `Abs`, `Max`, `Min`, `Floor`, `Ceiling`, `Truncate` and `Round(value)` of `double` and `float`, and all the methods of `decimal` other than `Clamp`: CawdTranslation knows their exact result.
+ `DivRem(sbyte, sbyte)` and `DivRem(short, short)`: -128 / -1 gives -128 without exception, so the quotient and the remainder don't always give the first argument back.
+ `DivRem` with an `out` parameter, whose name, `result`, is that of the returned value in a condition.
+ `BigMul` that returns the high part of the product, an `Int128` or a `UInt128`.

The result of `System.MathF.ReciprocalSqrtEstimate` depends on the processor for a negative subnormal value: NaN with AVX-512, and negative infinity without it. Its contract says nothing about the result for these values.

adpt generates the precondition `max >= min` for `Clamp` of `double` and `float`, which also rejects NaN, although .NET accepts it. It is replaced by `!(min > max)`: remove the generated one if adpt adds it again.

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
| `MethodBase.Run()` | `NoThrow`, no precondition | The base method whose contract `MethodDerived.Run()` inherits. |
| `MethodDerived.Run()` | Empty `InheritDoc` | An inherited contract found in the overridden method of a base class. |
| `BothBase.Run()` | `NoThrow`, no precondition | The base method whose contract `Both.Run()` inherits. |
| `IBoth.Run()` | Not `NoThrow`, no precondition | An interface member whose contract `Both.Run()` does not inherit. |
| `Both.Run()` | Empty `InheritDoc` | A method that both overrides a base method, `BothBase.Run()`, and implements an interface member, `IBoth.Run()`: the inherited contract is that of the overridden method. |
| `Extensions.Measure(string)` | `NoThrow`, no precondition | An extension method, called in its reduced form `value.Measure()`: the client must look up the static method that the reduced form comes from. |
| `Counter.op_Increment(Counter)` | `NoThrow`, no precondition | A user-defined `++` operator of a structure, called implicitly by `value++`. |
| `Handler.Invoke()` | `NoThrow`, no precondition | The `Invoke` method of a delegate type. The contract is wrong on purpose, since a delegate runs whatever method it refers to: the analyzer must ignore it and treat an invocation as a call to an unknown target. |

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
| `HolderBothBase.Value` | Getter and setter `NoThrow` | The base property whose contract `HolderBoth.Value` inherits. |
| `IHolderBoth.Value` | Getter and setter not `NoThrow` | An interface property whose contract `HolderBoth.Value` does not inherit. |
| `HolderBoth.Value` | Empty `InheritDoc` | A property that both overrides a base property, `HolderBothBase.Value`, and implements an interface property, `IHolderBoth.Value`: the inherited contract is that of the overridden property. |

In the tables above, `NoThrow` is the `ThrowBehavior.NoThrow` value of a contract, and a member that inherits its contract has an empty local contract. The members below inherit a contract and complete it with a local contract, which the client combines with the inherited one as specified in the *Inherited Contracts* section of the data model specification. They all inherit the contract of a member of `Completed`, named explicitly. The analyzer tests declare `Run` and the methods of `Completing` as methods that take a `string` named `value` and return an `int`, and both `Value` properties as `int` properties with a `get` and a `set` accessor.

| Member | Contract | Case tested |
| ------ | -------- | ----------- |
| `Completed.Run(string)` | `MayThrow`, with a precondition that throws `ArgumentNullException`, the postcondition `result >= 0` and the exception `InvalidOperationException` | The method whose contract the methods of `Completing` inherit. |
| `Completing.AddException(string)` | Local exception `FormatException`, `Unspecified` | A local exception added to the inherited one. The effective contract keeps the inherited precondition and postcondition, has both exceptions and is `MayThrow`. |
| `Completing.RemoveExceptions(string)` | Local `NoThrow` | A local `NoThrow` that removes the inherited exception. The effective contract keeps the inherited precondition and postcondition, has no exception and is `NoThrow`. |
| `Completing.ReplacePreconditions(string)` | Local precondition `value.Length > 0` that throws `ArgumentException` | Local preconditions that replace the inherited one. |
| `Completing.RemovePreconditions(string)` | Local precondition `true` that throws `ArgumentException` | A precondition that always holds, which removes all inherited preconditions. |
| `Completing.AddPostcondition(string)` | Local postcondition `result < 100` | A local postcondition that follows the inherited one. |
| `Completed.Value` | Getter `MayThrow` with the exception `InvalidOperationException`, setter `NoThrow` with a precondition `value >= 0` that throws `ArgumentOutOfRangeException` | The property whose contract `Completing.Value` inherits. |
| `Completing.Value` | No getter contract, setter `MayThrow` with the local exception `InvalidOperationException` | A `null` accessor contract, handled as an empty local contract: the getter has the inherited contract. A local `MayThrow` that replaces an inherited `NoThrow`: the setter keeps the inherited precondition and can throw `InvalidOperationException`. |

The types below have invariants and no method or property contract. The catalog returns only the invariants declared for a type: the client combines them with those of its base types and of the interfaces it implements. The analyzer tests declare `Count` and `Capacity` as `int` properties, `Bounded` as a class that implements `IBounded`, and `BoundedDerived` as a class derived from `Bounded`.

| Type | Invariants | Case tested |
| ---- | ---------- | ----------- |
| `IBounded` | `Capacity > 0` | The interface whose invariants hold for `Bounded` and `BoundedDerived`. |
| `Bounded` | `Count >= 0` and `Count <= Capacity`, in that order | A type with several invariants, one of them on two properties, that also gets the invariants of an implemented interface. |
| `BoundedDerived` | `Count < 10` | A type that also gets the invariants of its base class and, through it, of an interface. |

Every other type has no invariant.

### Version `2.0.0.0`

`fake0123456789/2.0.0.0/contracts.json` describes a second version of the same assembly, with a single contract, so that a client can check that it selects the version of the catalog that matches the version of the assembly exactly, not a lower one. The analyzer tests compile the assembly with version `2.0.0.0` for this case, and declare `Versioned.Run` as a static method without parameters.

| Method | Contract | Case tested |
| ------ | -------- | ----------- |
| `Versioned.Run()` | `NoThrow`, no precondition | A contract that version `1.0.0.0` does not have: it is found only if version `2.0.0.0` is selected. |

The name was chosen so that it cannot match a real assembly. Do not remove these files or change their contracts without updating the tests that depend on them.
