# Contracts

Code contract files packed into the catalog when it is built, one per assembly and version:

```
Contracts/<assembly name>/<assembly version>/contracts.json
```

Each file uses the code contract file format version 1.0, and the version directory name is the assembly version with four parts, in canonical form. See the Packer section of the [specification](../../Doc/ContractCatalog-Specification.md). Files other than `contracts.json`, such as this one, are ignored by the packer.
