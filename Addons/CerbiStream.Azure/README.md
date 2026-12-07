# CerbiStream.Azure

Azure destinations for CerbiStream: Service Bus, Storage Queues, Blobs, and Service Bus scoring shipper.

## Install

```bash
dotnet add package CerbiStream
dotnet add package CerbiStream.Azure
```

Or install everything:

```bash
dotnet add package CerbiStream.All
```

## Usage

See the repository [migration guide](https://github.com/Zeroshi/Cerbi-CerbiStream/blob/master/docs/MIGRATION-3.0.md) and [DEPENDENCY-SPLIT](https://github.com/Zeroshi/Cerbi-CerbiStream/blob/master/docs/DEPENDENCY-SPLIT.md).

Add-on destinations register through the existing CerbiStream builder / options APIs and remain under governance when you use `AddCerbiStream()` (wrap-all from 2.1.0 / 3.0.0).
