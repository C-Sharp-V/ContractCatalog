# Contract Catalog - Specification

This is the specification document for the contract catalog used in C#V components.

## Summary

This section is informative only and provides context.

C#V components that need to know about code contracts for the .NET runtime and third-party libraries can load this catalog, and query it. For instance the C#V analyzer can warn a user if the contract for an API they are using is unavailable. The C#V converter to Dafny can load the contract of a known API and add preconditions and postconditions around that call.

This catalog is provided separately so that when a new version with more code contracts is available, the component that uses it doesn't have to be recompiled and republished. For that to work (excluding analyzers, see below) the project that references the component just needs to specify explicitly the updated version of the contract catalog to use, and more generally to rely on the NuGet package version resolution system to pick the version.

In the case of an analyzer this version experiments with a loading pattern where the analyzer doesn't ship with the contract catalog it references, but is installed with other tools that do, and at runtime a contract catalog package will be available to be loaded alongside the analyzer.

## Architecture

The contract catalog is a .NET library compiled for netstandard 2.0, to ensure it can be used by the C#V analyzer. The contract catalog and the C#V analyzer both target the x64 platform only, and do not target arm64.

This assembly references the data model assembly as an ordinary package, which includes the `Microsoft.Bcl.HashCode` assembly, to ensure it will be loaded by a Roslyn analyzer. The version of `System.Text.Json` the data model depends on for serializer contexts is not packaged and is the minimum version that supports this feature. It should not create problems when loaded. Similar issues exist for `System.Collections.Immutable` and `System.Memory`. Making sure that compatible versions are loaded is the responsibility of the client.

The catalog contains:
+ Contracts for all supported assemblies, stored as binary data in embedded resources.
+ Query methods that enable a client to enumerate the assemblies of the catalog, and the namespaces, types, methods and properties of each assembly version.
+ Query methods that enable a client to obtain, from information about a method, a `MethodContract` object as defined by the [Data Model][data-model-spec] version 7.0.
+ Query methods that enable a client to obtain, from information about a property or an indexer, a `PropertyContract` object as defined by the same version of the data model. In this document, "property" includes indexers.
+ Query methods that enable a client to obtain, from information about a type, the list of `Invariant` objects of that type, as defined by the same version of the data model.

The catalog relies on a custom reader to get the contract from resources and create the `MethodContract`, `PropertyContract` and `Invariant` objects.

The catalog doesn't return `TypeContract` objects: a client gets the invariants of a type, and the contract of each of its methods and properties, with separate queries. This way each part of a contract has exactly one query that returns it.

A `MethodContract` or `PropertyContract` object may contain a reference to an inherited member in its `InheritDoc` member. This reference can be used to query the catalog again, recursively, until the final object is reached. This chain of queries can contain a cycle; it is the responsibility of the client to avoid it and stop querying the contract catalog. Each object of the chain can also have a contract of its own, which completes the contract it inherits. The catalog returns each object as stored: combining the contracts of the chain into the effective contract of the member, as specified in the *Inherited Contracts* section of the [Data Model][data-model-spec], is the responsibility of the client.

A debug version of the package, with the `-Debug` suffix, is provided to assist in debugging a client assembly.

Unless specified otherwise, all reference types, including `String`, are non-nullable.

Unless specified otherwise, all method arguments must be non-null, otherwise the method throws `ArgumentNullException`.

The contract catalog contains three projects (discounting test projects):
+ The main library, published in the package and the subject of this specification.
+ The reader/writer library used to serialize and deserialize resource files. This one is published alongside the main library so that the library can read and deserialize resource files. This library is not visible to the client and has `internal` APIs visible to the packer, the main library and the test projects only. See the [Reader Writer](#reader-writer) section.
+ The packer tool, that runs before the library compiles, generating the resource files the library depends on using the writer. This tool is not published. See the [Packer](#packer) section.

The reader/writer could be shared code instead of a separate project, but this is not worth the organizational tradeoff. The additional loading time entailed by using a separate library is not significant enough.

## Resources

Resources are stored as embedded files. Each file contains contracts for one assembly, is called `contracts.bin` and stored in the `<assembly name>/<assembly version>` subdirectory of a resource directory. They contain binary data to be deserialized using a custom reader (see the [Reader Writer](#reader-writer) section) into an `AssemblyContract` object and all other objects it references.

Resources that don't follow this two-level path and file name are ignored.

Reading and deserializing the data is a lazy operation executed when the data is needed by the client.

After deserialization the `AssemblyContract` is browsed to fill tables as specified in the [Filling Dictionaries](#filling-dictionaries) section. Once read, the stream holding the data is discarded. Since the dictionaries contain the loaded contracts each resource is loaded at most once, barring concurrent load when the resource is loaded from multiple threads at the same time, in which case all instances but one are discarded.

In the project, resources have an associated logical name that uses the `%(RecursiveDir)%(Filename)%(Extension)` format. To locate a resource file, the catalog splits the resource name using the `\` or `/` separator, to obtain the assembly name directory, the version directory and the resource file name.

## Queries

`ContractCatalog` is a static class, resides in the `CSharpV.Contracts.Catalog` namespace, and provides all query methods.

Queries don't throw exceptions (after validating arguments) unless it is `OutOfMemoryException`. If an exception occurs during a query, it is caught and a "last error" property is set with information about the exception (see below). These properties are nullable `Exception` objects, static, initialized to `null`. A new exception replaces `null` (in an atomic operation), but all subsequent exceptions are silently discarded so that only the first error is recorded.
+ Exceptions thrown during a call to `ReadAssemblyContract` are stored in the `LastReadException` property.
+ All other exceptions caught are stored in the `LastException` property.

An analyzer using the contract catalog is expected to report these exceptions as errors during the build phase.

When looking up an assembly name, case-insensitive ordinal comparison is used. When looking up a namespace, a type name, a type signature, a method signature or a property signature, case-sensitive ordinal comparison is used.

Lists of names returned by queries are sorted using ordinal comparison and don't contain duplicates, so that a client that generates files from them is deterministic.

### Thread safety

The contract catalog must expect all methods to be called concurrently, and keeps a global cache of loaded resources.

Dictionaries built in the [Filling Dictionaries](#filling-dictionaries) section are built only once, even if the first queries are concurrent, for example with `Lazy<T>`. Only the `ResetResourceList` test method causes them to be built again (see the [Reset Methods](#reset-methods) section).

### Unique ID

Each combination of assembly name and version has a unique ID, `{assemblyName-upper}/{version}`, with `{assemblyName-upper}` the assembly name converted to upper-case using the invariant culture (to help ensure uniqueness) and `{version}` the assembly version with all four parts separated by dots.

### Filling Dictionaries

Before the first query the class fills two dictionaries and a list:
+ A dictionary of `string` / `ImmutableArray<Version>` from the list of resources. Each resource name has the format assembly name / version / file name. The assembly name is converted to upper-case using the invariant culture and is used as a key in the dictionary, each version (valid by construction, since the packer only created valid version directories) is added to the corresponding list and the file name is ignored. This dictionary is used later by the `TryGetAssemblyVersionList` method.
+ A dictionary of `string` / `string` that associates the unique ID made from the assembly name and the version to the corresponding resource name.
+ The list of assembly names, in their original casing, as they appear in resource names. Resources that are ignored as specified in the [Resources](#resources) section don't contribute a name. If two names differ only by case, which the packer prevents, the first one in the list of resources is kept. The list is sorted using ordinal comparison. This list is the value of the `AssemblyNameList` property.

The class keeps a dictionary of loaded resources, that associates the unique ID of each resource loaded with the tables of its `AssemblyContract` (see below). This dictionary is initially empty. A resource that is not found or failed to load is recorded in the same dictionary with empty tables and marked as not loaded, so that it is not read again and queries for it find no method, property, namespace or type.

This dictionary is shared by all threads and supports concurrent access, for instance by using `ConcurrentDictionary`.

Once an `AssemblyContract` is loaded from resources, its tables are built.

The method table is a dictionary of `string` / `MethodContract` with an entry for each method of each type in each namespace:
+ The key is the full method signature `{Namespace}.{TypeName}.{Signature}`, built from the `Signature` member of the `TypeContract` object (the declaring type signature, which is `{Namespace}.{TypeName}`), a dot and the `Signature` member of the `MethodContract` object, as described in the [data model][data-model-spec]. This is the string the packer checks for uniqueness (see the [Packer](#packer) section), and the documentation comment ID of the method without its `M:` prefix.
+ The value is the `MethodContract` object.

The property table is a dictionary of `string` / `PropertyContract` with an entry for each property of each type in each namespace:
+ The key is the full property signature `{Namespace}.{TypeName}.{Signature}`, built from the `Signature` member of the `TypeContract` object, a dot and the `Signature` member of the `PropertyContract` object, as described in the [data model][data-model-spec]. This is the documentation comment ID of the property without its `P:` prefix.
+ The value is the `PropertyContract` object.

The packer checks that full method signatures and full property signatures are unique within an assembly, methods and properties together (see the [Packer](#packer) section), so a string is never a key of both tables.

The invariant table is a dictionary of `string` / `ImmutableArray<Invariant>` with an entry for each type in each namespace:
+ The key is the `Signature` member of the `TypeContract` object, `{Namespace}.{TypeName}`. This is the documentation comment ID of the type without its `T:` prefix.
+ The value is the `Invariants` member of the `TypeContract` object, in the same order. It can be empty.

Every `TypeContract` object has an entry, whether it has invariants or not, so that the table tells a type with no invariant from a type that the catalog doesn't know. The packer checks that type signatures are unique within an assembly (see the [Packer](#packer) section), so no entry is replaced. Unlike the namespace table, the invariant table includes a `TypeContract` object whose `Signature` member doesn't start with `{Namespace}.`, which the packer prevents.

The namespace list contains the `Namespace` member of each `NamespaceContract` object.

The namespace table is a dictionary with an entry for each namespace of the namespace list:
+ The key is the namespace.
+ The value is the list of type names of the namespace, a dictionary that associates each type name of that list with the list of method signatures of the type, and a dictionary that associates each type name of that list with the list of property signatures of the type.

The type name of a `TypeContract` object is its `Signature` member without the `{Namespace}.` prefix, where `{Namespace}` is the `Namespace` member of the `NamespaceContract` object that contains it. The list of type names of a namespace contains the type names of the `TypeContract` objects of all `NamespaceContract` objects with that namespace, whether these objects have methods, properties, both or neither. A `TypeContract` object whose `Signature` member doesn't start with `{Namespace}.` followed by at least one character, which the packer prevents, is not included in the namespace table, but its methods are included in the method table and its properties in the property table.

The list of method signatures of a type contains the `Signature` member of each `MethodContract` object of all the `TypeContract` objects of the namespace with that type name. The list of property signatures of a type contains the `Signature` member of each `PropertyContract` object of the same `TypeContract` objects.

Keys of the method table, of the property table, of the invariant table and of the namespace table are compared using case-sensitive ordinal comparison. All lists of names are sorted using ordinal comparison and don't contain duplicates. Lists of invariants keep the order of the `TypeContract` object and are not sorted. A list can be empty: a `NamespaceContract` object can have no type, and a `TypeContract` object no invariant, no method or no property.

The method table, the property table, the invariant table, the namespace list and the namespace table together are the tables of the `AssemblyContract` object. The tables are built completely before they are added to the dictionary of loaded resources, and are never modified afterward, so that a concurrent query never sees a partially filled table. If another thread has added tables for the same unique ID in the meantime, these tables are kept and used, and the new ones are discarded.

### Getting the Tables of an Assembly Version

Queries that take an assembly name and a version get the tables of that assembly version as follows:
+ Get the unique ID from the assembly name and the version (see the [Unique ID](#unique-id) section).
+ If the unique ID is a key in the dictionary of loaded resources, get its tables.
+ Otherwise, look up the unique ID in the dictionary of resource names, read the resource, using the resource name found, into a byte array, load it with `ReadAssemblyContract` and build the tables of the `AssemblyContract` object. If the unique ID is not found, or if reading the resource or `ReadAssemblyContract` throws an exception, the tables are empty and marked as not loaded. Only exceptions thrown by `ReadAssemblyContract` itself are stored in `LastReadException`; other exceptions are stored in `LastException`.
+ Add the tables to the dictionary of loaded resources, as specified in the [Filling Dictionaries](#filling-dictionaries) section.

### TryGetAssemblyVersionList

The contract catalog provides the following method:

`bool TryGetAssemblyVersionList(string assemblyName, out ImmutableArray<Version> assemblyVersionList)`

`assemblyName` must not be empty, otherwise the method throws `ArgumentException`.

If `assemblyName`, converted to upper-case using the invariant culture, can be found in the dictionary created at the first query, this method returns `true` and `assemblyVersionList` contains at least one entry. Each entry is a `System.Version` object. The list may contain the `0.0.0.0` version, but it contains only valid versions (for a .NET assembly) with all four parts set. It never contains anything like `1.0.0.-1`, for instance. The list is sorted in ascending order (for versions) and doesn't contain duplicates.

Otherwise, `assemblyName` is not a known assembly: the method returns `false` and an empty list.

Given an assembly, its current version and `assemblyVersionList`, one can figure out which is the closest version the catalog supports for this assembly.

### TryGetMethodContract

Once a client has obtained the `assemblyVersionList` object, they are responsible for selecting the version they want. Then, given a version they can call the following method:

`bool TryGetMethodContract(string assemblyName, Version version, string fullMethodSignature, out MethodContract methodContract)`

`assemblyName` and `fullMethodSignature` must not be empty, otherwise the method throws `ArgumentException`.

`version` must have all four parts filled, with each part between 0 and 65535. If the parameter is not valid, the method throws `ArgumentException`.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section. At this point we have obtained the method table of the assembly, which is empty if its resource could not be loaded.

`fullMethodSignature` can be obtained from the Roslyn documentation comment ID for the method by skipping the `M:` prefix (if the prefix is not stripped, the method will return `false`).

Finally, the contract catalog looks up `fullMethodSignature` in the method table to get the `MethodContract` object.

If the method signature cannot be found, the method returns `false`.

Otherwise, this method returns `true` and sets `methodContract` to the object found. Its `Contract` member contains the preconditions, postconditions, exceptions and throw behavior of this method, stored in the catalog.

If the method returns `false`, `methodContract` is set to `MethodContract.Empty`.

The `MethodContract.InheritDoc` member may contain either:
+ `null`. No further action is expected from the client. The `Contract` member contains the contract. Its `ThrowBehavior` member, if equal to `ThrowBehavior.Unspecified`, has the same meaning as `ThrowBehavior.MayThrow`, as specified in the *Inherited Contracts* section of the [Data Model][data-model-spec]. If the precondition, postcondition and exception collections are all empty, and `ThrowBehavior` is not `ThrowBehavior.NoThrow`, it only means the method has no contract.
+ `FullMemberName.Empty`, in which case the client is expected to locate the interface, or the base method, that this value implies, then call the contract catalog methods again.
+ A reference to a `FullMemberName` object, in which case the client is expected to locate the method this value refers to, then query the contract catalog again.

In the last two cases, the `Contract` member is the local contract of the method, which completes the inherited contract. It is equal to `MemberContract.Empty` if the method adds nothing to it.

For the non-null case it is possible that the client would end up in a cycle. It is the responsibility of the client to avoid this cycle.

To help clients follow the chain of inherited method documentation the following method is also available:

`bool TryGetMethodContract(string assemblyName, Version version, FullMemberName fullMemberName, out MethodContract methodContract)`

It takes a `FullMemberName` object instead of a `fullMethodSignature` and otherwise performs identically, the key in the method table being `{Namespace}.{TypeName}.{Signature}` built from the members of `fullMemberName`. Given a `fullMemberName` the client must determine which assembly and which version to use, with a call to `TryGetAssemblyVersionList` for that assembly.

If `fullMemberName.IsValid` is `false` (which is the case for `FullMemberName.Empty`) the method throws `ArgumentException`.

Since a `FullMemberName` object can name a method or a property, `fullMemberName` can be the full name of a property. The method looks it up in the method table only, and returns `false` as for any other name that is not found.

### TryGetPropertyContract

Properties are queried in the same way as methods, with the following method:

`bool TryGetPropertyContract(string assemblyName, Version version, string fullPropertySignature, out PropertyContract propertyContract)`

`assemblyName` and `version` are validated as for `TryGetMethodContract`. `fullPropertySignature` must not be empty. If an argument is not valid, the method throws `ArgumentException`.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section. At this point we have obtained the property table of the assembly, which is empty if its resource could not be loaded.

`fullPropertySignature` can be obtained from the Roslyn documentation comment ID for the property or the indexer by skipping the `P:` prefix (if the prefix is not stripped, the method will return `false`).

Finally, the contract catalog looks up `fullPropertySignature` in the property table to get the `PropertyContract` object.

If the property signature cannot be found, the method returns `false` and sets `propertyContract` to `PropertyContract.Empty`.

Otherwise, this method returns `true` and sets `propertyContract` to the object found. Its `GetterContract` and `SetterContract` members contain the preconditions, postconditions, exceptions and throw behavior of each accessor, stored in the catalog:
+ The client uses `GetterContract` when it reads the property, and `SetterContract` when it writes the property, whether with a `set` or an `init` accessor.
+ A `null` member means that the catalog has no contract for this accessor. Except when the contract of the property is combined with an inherited contract (see below), it doesn't mean that the property has no such accessor, and it doesn't mean that the accessor has no contract either: the contract of the accessor is unknown.
+ A member can be a contract for an accessor that the property doesn't have. The client never uses it, since it only looks for the contract of an accessor that it calls.

The `PropertyContract.InheritDoc` member may contain either:
+ `null`. No further action is expected from the client. `GetterContract` and `SetterContract` contain the contract. As for methods, a `ThrowBehavior` member equal to `ThrowBehavior.Unspecified` has the same meaning as `ThrowBehavior.MayThrow`.
+ `FullMemberName.Empty`, in which case the client is expected to locate the interface, or the base property, that this value implies, then call the contract catalog methods again.
+ A reference to a `FullMemberName` object, in which case the client is expected to locate the property this value refers to, then query the contract catalog again.

In the last two cases, `GetterContract` and `SetterContract` are the local contracts of the accessors, which complete the contracts of the same accessors in the inherited contract. When the client combines them, a `null` accessor contract is handled as `MemberContract.Empty`, as specified in the *Inherited Contracts* section of the [Data Model][data-model-spec], whether it is a local contract, which then adds nothing to the inherited contract, or the contract of an accessor of the inherited property. In this case, a `null` member doesn't mean that the contract of the accessor is unknown.

As for methods, it is possible that the client would end up in a cycle, and it is the responsibility of the client to avoid it.

To help clients follow the chain of inherited property documentation the following method is also available:

`bool TryGetPropertyContract(string assemblyName, Version version, FullMemberName fullMemberName, out PropertyContract propertyContract)`

It takes a `FullMemberName` object instead of a `fullPropertySignature` and otherwise performs identically, the key in the property table being `{Namespace}.{TypeName}.{Signature}` built from the members of `fullMemberName`. Given a `fullMemberName` the client must determine which assembly and which version to use, with a call to `TryGetAssemblyVersionList` for that assembly.

If `fullMemberName.IsValid` is `false` (which is the case for `FullMemberName.Empty`) the method throws `ArgumentException`.

The method looks up `fullMemberName` in the property table only: if it is the full name of a method, the method returns `false`.

Note: the `InheritDoc` member of a `PropertyContract` object produced by ADPT always names a property, and the `InheritDoc` member of a `MethodContract` object always names a method, since ADPT skips the members that inherit the documentation of another kind of member. A client therefore follows the `InheritDoc` member of a property with `TryGetPropertyContract`, and that of a method with `TryGetMethodContract`.

### TryGetTypeInvariants

The invariants of a type are queried with the following method:

`bool TryGetTypeInvariants(string assemblyName, Version version, string fullTypeSignature, out ImmutableArray<Invariant> invariantList)`

`assemblyName` and `version` are validated as for `TryGetMethodContract`. `fullTypeSignature` must not be empty. If an argument is not valid, the method throws `ArgumentException`.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section. At this point we have obtained the invariant table of the assembly, which is empty if its resource could not be loaded.

`fullTypeSignature` can be obtained from the Roslyn documentation comment ID for the type by skipping the `T:` prefix (if the prefix is not stripped, the method will return `false`).

Finally, the contract catalog looks up `fullTypeSignature` in the invariant table to get the list of invariants.

If the type signature cannot be found, the method returns `false` and sets `invariantList` to an empty list.

Otherwise, this method returns `true` and sets `invariantList` to the list found. This list is empty if the type has no invariant in the catalog. Each `Invariant` object holds a condition that is true for an instance of the type after any of its constructors returns, and before and after each call to one of its public methods or accessors.

The list contains only the invariants declared for the type itself. An invariant of a base type, or of an interface the type implements, also holds for an instance of the type, but the catalog doesn't know the base types and interfaces of a type. It is the responsibility of the client to locate them and query the catalog again for each of them, possibly in another assembly.

The following method is also available:

`bool TryGetTypeInvariants(string assemblyName, Version version, FullTypeName fullTypeName, out ImmutableArray<Invariant> invariantList)`

It takes a `FullTypeName` object instead of a `fullTypeSignature` and otherwise performs identically, the key in the invariant table being `{Namespace}.{TypeName}` built from the members of `fullTypeName`. Given a `fullTypeName` the client must determine which assembly and which version to use, with a call to `TryGetAssemblyVersionList` for that assembly.

If `fullTypeName.IsValid` is `false` (which is the case for `FullTypeName.Empty`) the method throws `ArgumentException`.

### Enumeration

The following members let a client enumerate the content of the catalog, for example to list the types, methods and properties that have a contract and then get the invariants of each type with `TryGetTypeInvariants`, and the contract of each method and property with `TryGetMethodContract` and `TryGetPropertyContract`. A client starts with `AssemblyNameList`, gets the versions of each assembly with `TryGetAssemblyVersionList`, then, for an assembly version, calls `TryGetNamespaceList`, `TryGetTypeNameList` for each namespace, and `TryGetMethodSignatureList` and `TryGetPropertySignatureList` for each type.

These members return names only. `TryGetTypeInvariants`, `TryGetMethodContract` and `TryGetPropertyContract` remain the only way to get a contract.

#### AssemblyNameList

`ImmutableArray<string> AssemblyNameList { get; }`

This static property returns the list of assembly names built from the list of resources, as specified in the [Filling Dictionaries](#filling-dictionaries) section. It is built at the first query and then doesn't change, except after a call to the `ResetResourceList` test method (see the [Reset Methods](#reset-methods) section). Getting it doesn't load any resource. The list is empty if the catalog has no resource.

For each name of the list, `TryGetAssemblyVersionList` returns `true`.

#### TryGetNamespaceList

`bool TryGetNamespaceList(string assemblyName, Version version, out ImmutableArray<string> namespaceList)`

`assemblyName` and `version` are validated as for `TryGetMethodContract`, and the method throws `ArgumentException` under the same conditions.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section.

If the tables are marked as not loaded, the method returns `false` and an empty list.

Otherwise, the method returns `true` and sets `namespaceList` to the namespace list of the assembly version. This list is empty if the `AssemblyContract` object has no namespace.

#### TryGetTypeNameList

`bool TryGetTypeNameList(string assemblyName, Version version, string namespaceQualifiedName, out ImmutableArray<string> typeNameList)`

`assemblyName` and `version` are validated as for `TryGetMethodContract`. `namespaceQualifiedName` must not be empty. If an argument is not valid, the method throws `ArgumentException`.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section, then looks up `namespaceQualifiedName` in the namespace table.

If the namespace cannot be found, which is always the case if the tables are marked as not loaded, the method returns `false` and an empty list.

Otherwise, the method returns `true` and sets `typeNameList` to the list of type names of the namespace. This list can be empty. It contains the types that have only methods, only properties, both or neither, with or without invariants.

For each type name `{TypeName}` of the list, `TryGetTypeInvariants` returns `true` when called with the same assembly name and version, and the full type signature `{namespaceQualifiedName}.{TypeName}`. As for members, the catalog doesn't check the format of the names it lists: a client that calls the overload of `TryGetTypeInvariants` that takes a `FullTypeName` object must be prepared for an `ArgumentException` if the name is not valid, or use the overload that takes a full type signature.

Note: as specified in the [data model][data-model-spec], containing types that come before the first generic one are represented as part of the namespace. For instance, the type nested in a non-generic type `Ns.Outer` is listed in the `Ns.Outer` namespace.

#### TryGetMethodSignatureList

`bool TryGetMethodSignatureList(string assemblyName, Version version, string namespaceQualifiedName, string typeName, out ImmutableArray<string> methodSignatureList)`

`assemblyName` and `version` are validated as for `TryGetMethodContract`. `namespaceQualifiedName` and `typeName` must not be empty. If an argument is not valid, the method throws `ArgumentException`.

The method gets the tables of the assembly version as specified in the [Getting the Tables of an Assembly Version](#getting-the-tables-of-an-assembly-version) section, then looks up `namespaceQualifiedName` in the namespace table, and `typeName` in the dictionary of type names of that namespace. The namespace and the type name are looked up separately, so that a type is found only in its own namespace even if `{namespaceQualifiedName}.{typeName}` is the same string for another combination of namespace and type name.

If the namespace or the type name cannot be found, the method returns `false` and an empty list.

Otherwise, the method returns `true` and sets `methodSignatureList` to the list of method signatures of the type. This list can be empty.

For each signature `{Signature}` of the list, `TryGetMethodContract` returns `true` when called with the same assembly name and version, and the full method signature `{namespaceQualifiedName}.{typeName}.{Signature}`. The catalog doesn't check the format of the names it lists: a client that calls the overload of `TryGetMethodContract` that takes a `FullMemberName` object must be prepared for an `ArgumentException` if the name is not valid, or use the overload that takes a full method signature.

#### TryGetPropertySignatureList

`bool TryGetPropertySignatureList(string assemblyName, Version version, string namespaceQualifiedName, string typeName, out ImmutableArray<string> propertySignatureList)`

Arguments are validated as for `TryGetMethodSignatureList`, and the method throws `ArgumentException` under the same conditions.

The method gets the tables of the assembly version and looks up the namespace and the type name as `TryGetMethodSignatureList` does.

If the namespace or the type name cannot be found, the method returns `false` and an empty list.

Otherwise, the method returns `true` and sets `propertySignatureList` to the list of property signatures of the type. This list can be empty. For a given type, `TryGetMethodSignatureList` and `TryGetPropertySignatureList` both return `true` or both return `false`.

For each signature `{Signature}` of the list, `TryGetPropertyContract` returns `true` when called with the same assembly name and version, and the full property signature `{namespaceQualifiedName}.{typeName}.{Signature}`. As for methods, the catalog doesn't check the format of the names it lists: a client that calls the overload of `TryGetPropertyContract` that takes a `FullMemberName` object must be prepared for an `ArgumentException` if the name is not valid, or use the overload that takes a full property signature.

### Reset Methods

Two internal methods, visible only to the test projects, reset the state of the catalog. Their main use is to help testing the library, as set-up or tear-down steps. A test project should wait until all queries are completed before calling them.
+ `ResetLoadedResources` clears the dictionary of loaded resources, including resources that failed to load, and clears errors. It leaves the dictionaries built from the list of resources untouched.
+ `ResetResourceList` discards the dictionaries built from the list of resources, so that the next query builds them again, as specified in the [Filling Dictionaries](#filling-dictionaries) section. It leaves the dictionary of loaded resources and errors untouched.

The resources are read from the `ResourceAssembly` property, an internal static `Assembly` visible only to the test projects, whose default value is the catalog assembly. A test project can replace it with an assembly of its own, such as a subclass of `Assembly` that provides resources created in memory. The list of resources is read from the new assembly at the first query, or at the first query after a call to `ResetResourceList`.

## Reader Writer

This section is dedicated to the library that reads from and writes to binary files to serialize and deserialize `AssemblyContract` objects.

Only objects from the [data model][data-model-spec], enums, collections (the item type must be one of the supported types) and `string` are supported. Version 7.0 of the data model has no `Boolean` member, so `bool` is not supported.

For objects from the data model, the order in which members are serialized and deserialized is the order in the tables in the [data model][data-model-spec] specification.

The binary format doesn't contain any header or version, because the contract catalog both reads and writes it, and never exchanges this data with another component. The [Architecture](#architecture) section specifies the version of the data model to use, and the `C-Sharp-V.DataModel` package version is the ultimate reference as to which version of the data model a given contract catalog refers to.

The library reads and writes integers using little endian.

### WriteAssemblyContract

To write a contract, use the following method:

`void WriteAssemblyContract(Stream stream, AssemblyContract assemblyContract, out int length)`

The stream must be writable but doesn't have to be seekable. No check is made to ensure the current position is zero.

Starting from the `assemblyContract` object, the method serializes data to the stream. Since the list of supported objects is known, each object has a known list of members. For each of them:
+ If a reference to another object:
  * If the type is nullable, write: zero if the reference is `null`, otherwise FFFFFFFF, as a 32-bit value.
  * If the reference is not null, the other object is serialized, recursively.
+ If an enum, the data is converted to an `int` then written down as a 32-bit value, little endian.
+ If a collection of items the item type is known. The method writes the number of items as a 32-bit value, little endian, then each item in turn.
+ If a `string` the method converts the string to an array of bytes using UTF8, then writes down the 32-bit array length followed by the array bytes. The array bytes are padded with zeroes (not included in the length) at the end to align the number of bytes written to a multiple of 4 bytes.

Upon return `length` contains the number of bytes written to the stream.

### ReadAssemblyContract

To read a contract, use the following method:

`AssemblyContract ReadAssemblyContract(byte[] data)`

While serializing an object always succeeds, deserializing can fail. In the rest of this section, *throws* means throw an `InvalidDataException` with a message that is `{type}.{name}: {reason}.` where `{type}` and `{name}` are the type of the object and the name of the member being deserialized, respectively, and `{reason}` is the reason for failure. The reason does not end with a period.

Before reading from the byte array the method checks whether the position after the read would exceed its length. If it would, it throws with `Data length exceeded`.

Assuming an `assemblyContract` root object, the method deserializes data from the byte array. Since the list of supported objects is known, each object has a known list of members. For each of them:
+ If a reference to another object:
  * If the type is nullable, reads a 32-bit value. If the value is zero the reference is set to `null`; if the value is different from FFFFFFFF the method throws with `Invalid nullable reference`.
  * Otherwise the reference is not null and this other object is deserialized, recursively.
+ If an enum, the method reads an `int` as a 32-bit value, little endian, then converts it to an enum value. If the enum value is not one of the defined values it throws with `Invalid enum value '{0}'` where `{0}` is the `int` value read.
+ If a collection of items the item type is known. The method reads the number of items as a 32-bit value, little endian, then loops to read each of them in turn. If the count is negative, it throws `Negative count of items ({0})` where `{0}` is the count.
+ If a `string` the method reads the 32-bit string length, then reads the corresponding amount of bytes and converts them from UTF8 (using a conversion that fails or throws on error), then skips the padding created by the writer (whether it contains zeroes or not). If the length is negative, it throws `Negative string size ({0})` where `{0}` is the length. If the conversion failed, it throws `Invalid string format`.

If there are remaining bytes not read in the array, the method throws `InvalidDataException` with `{0} unread trailing byte(s).` message (this message is not associated with a member name, and the period at the end is intended) where `{0}` is the number of bytes remaining.

## Packer

The packer is a tool run only during compilation of the contract catalog library. It has no help and only informational messages if an error occurs.

It takes the following parameters:
+ The path to a directory containing subdirectories as described in the [resources](#resources) section. These directories contain json files using the format described in the [Code Contract File Format][code-contract-format-spec] specification. The tool supports version 3.0 of this format, which holds a code contract that follows version 7.0 of the [data model][data-model-spec]. Versions 2.0 and 2.1 are not supported, and the packer rejects them: version 7.0 of the data model would silently lose their `NoThrow` members. The files of the git repository are migrated to version 3.0 beforehand, by hand, as specified in the [Code Contract File Format][code-contract-format-spec] specification. All files are expected to be included in the git repository. All assembly names must be unique when compared case-insensitively. All version subdirectories must be valid versions for a .NET assembly, with all four parts filled and in canonical form: each part is written in decimal with no sign, spaces or leading zeros, so that the directory name is identical to the string returned by `Version.ToString()` for that version. Each part must be between 0 and 65535, the range of the 16-bit values that assembly metadata uses to store a version.
+ The path to the resource directory where to write serialized files. Files are serialized using the [Reader Writer](#reader-writer) library, and are not expected to be included in the git repository.

The packer exits with an error message if these arguments are not provided. Additional arguments are ignored.

Before starting to enumerate, the tool cleans up the destination directory by removing all subdirectories. If the destination directory doesn't exist it is created. If cleaning up or creating the destination directory failed, the packer exits with an error message and the user must retry compiling the solution.

The tool enumerates directories and subdirectories in the first path, and for each of them:
+ Looks for a file called `contracts.json`.
+ Deserializes the file using the `System.Text.Json` deserializer, as an envelope around an `AssemblyContract` object. Deserialization uses the rules found in the [Code Contract File Format][code-contract-format-spec] specification. The deserializer rejects a string that is not valid UTF-16, such as one with a lone surrogate, so all strings of the `AssemblyContract` object are valid UTF-16 and are written to the resource file unchanged.
+ Checks that `FormatVersion` is 3.0 in the envelope, compared using ordinal comparison, and fails if it isn't, then keeps the `Contract` value, an `AssemblyContract` object.
+ Checks that all enum values are valid values as defined by their type, in the invariants of types and in the contracts of methods and of property accessors, including the `ThrowBehavior` member of each member contract.
+ Checks that the version directory name is a valid version in canonical form.
+ Checks that `Name` and `Version` members of the `AssemblyContract` match their respective directory names.
+ Checks that the `Namespace` member of each `NamespaceContract` object is unique within their assembly.
+ Checks that the `Signature` member of each `TypeContract` object starts with the `Namespace` member of the `NamespaceContract` object that contains it, followed by a dot and at least one character, and is unique within their assembly.
+ Checks that for all methods and properties the full signature `{Namespace}.{TypeName}.{Signature}` is unique within their assembly. Methods and properties are checked together, since a `FullMemberName` object doesn't tell them apart: a method and a property with the same full signature are an error.
+ Creates the corresponding subdirectory in resources if the directory doesn't already exist.
+ Creates a file called `contracts.bin` in the directory created at the previous step.
+ Serializes the `AssemblyContract` object using the writer library.

Strings are compared using ordinal comparison.

An assembly name directory with no version, or a version directory with no `contracts.json` file is an error. Files other than `contracts.json`, and subdirectories, are ignored by the packer.

If at any step an error occurs (invalid arguments, fails to deserialize, fails to read, write or create directories and so on) the program exits immediately with an error message on stderr and exit code 1.

Otherwise, the program exits with exit code 0 and no message.

## Test Contracts

The `Contracts` directory contains, in addition to the contracts of real libraries, the contracts of a fake assembly named `fake0123456789`, version `1.0.0.0`. They are written by hand, not produced by ADPT, and describe cases that the contracts of real libraries don't contain, such as an inherited contract named explicitly, a cycle of inherited contracts, an exception type that the client cannot resolve, a type with invariants, or a local contract that completes an inherited contract. The cases of local contracts include a local exception added to the inherited exceptions, a local `ThrowBehavior.NoThrow` that removes the inherited exceptions, local preconditions that replace the inherited ones, a single precondition whose condition is `true` that removes all of them, and a property that inherits its documentation with a `null` accessor contract. Clients of the catalog, such as the C#V analyzer, test these cases by compiling an assembly with this name and version from source. The name is chosen so that it cannot match a real assembly.

These contracts are part of the catalog: they are packed and shipped like any other, and the `fake0123456789` directory must not be removed. Changing them breaks the tests of the clients that depend on them. The `README.md` file of the `Contracts` directory lists each type with invariants, each method and each property, and the case it covers.

## Build Steps

Building the solution performs the following steps, in order:
+ The reader/writer library is compiled for netstandard 2.0, since the main library loads it at runtime.
+ The packer is compiled. It references the reader/writer library and the data model.
+ Before the main library is compiled, the packer runs with two arguments: the directory of json contract files in the git repository, `Contracts` in the main library's project directory, and the resource directory, `Resources/PackedContracts` in the same project directory. The main library declares the packer as a build dependency that it doesn't reference, so that the packer is always compiled first. The packer runs each time the main library is compiled. If it exits with a code other than 0, the build fails and the message the packer wrote on stderr is reported as a build error.
+ The main library is compiled. Every `contracts.bin` file found in the resource directory and its subdirectories is included as an embedded resource, with the `%(RecursiveDir)%(Filename)%(Extension)` logical name relative to the resource directory, so that each resource name is the assembly name, the assembly version and `contracts.bin`, separated by `\` or `/` depending on the platform the catalog is built on, as described in the [Resources](#resources) section.
+ The package is created. It contains the main library and the reader/writer library, and depends on the `C-Sharp-V.DataModel` and `C-Sharp-V.DataModelExtensions` packages (their `-Debug` variants for the debug package). It doesn't contain the packer. The Debug configuration produces the debug package, with the `-Debug` suffix (see the [Architecture](#architecture) section), and the Release configuration produces the regular package.

[data-model-spec]: https://github.com/C-Sharp-V/DataModel/blob/master/Doc/DataModel-Specification.md
[code-contract-format-spec]: https://github.com/C-Sharp-V/AdptCommand/blob/master/Doc/CSharpV-ADPT-CommandLine-Specifications.md#code-contract-file-format
