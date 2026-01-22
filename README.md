# SSH Client App

Putty-inspired SSH client for Windows built with WinForms and SSH.NET.

## Features

- Connect via password (default) or private key authentication.
- Built-in terminal view with command input.
- Connection profiles with Save/Delete and secure credential storage (Windows DPAPI).
- Profiles stored locally in `%AppData%\SshClientApp\connections.json`.

## Requirements

- Windows 10/11
- .NET 8 SDK

## Build

```bash
dotnet restore src/SshClientApp/SshClientApp.csproj
dotnet build src/SshClientApp/SshClientApp.csproj
```

## Run

```bash
dotnet run --project src/SshClientApp/SshClientApp.csproj
```

## Notes

- Passwords and key passphrases are encrypted per-user with DPAPI.
- This project uses `SSH.NET` for SSH connectivity.

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
