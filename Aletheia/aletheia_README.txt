ALETHEIA — File Integrity Verification
Version 1.0.1 | Windows / .NET 8 | MIT License
================================================

FEATURES
- Hash: SHA-256, SHA-512, SHA-1 (with security warning)
- Authenticode verification (X.509, online CRL/OCSP revocation)
- PGP signature verification via BouncyCastle 2.4.0 (.sig / .asc)
- Full report export (.txt with timestamp)
- Lightweight hash-only export
- Drag & drop support

REQUIREMENTS
- Windows 10/11
- .NET 8.0 Desktop Runtime (https://dotnet.microsoft.com/download/dotnet/8.0)

BUILD
  dotnet build Aletheia.sln -c Release
  (BouncyCastle.Cryptography 2.4.0 is restored automatically)

SECURITY NOTES
- SHA-1 and MD5 are flagged with a warning; use SHA-256 or SHA-512.
- Authenticode performs an online CRL/OCSP check; network access required.
- PGP key files larger than 10 MB are rejected (DoS precaution).

DEPENDENCIES
- BouncyCastle.Cryptography 2.4.0 (MIT)

LICENSE
MIT (c) 2025 Massimo Parisi (Antaresfil) — see LICENSE.txt
