# Listen Together

**Share what you're listening to.** Listen Together is a Windows desktop app that lets you share live audio from your PC with friends over the internet. Create a session, choose what to share, and invite other people to listen.

The app is designed for direct audio streaming between PCs. A small signalling and STUN server helps participants find and connect to each other; it does not carry the audio.

## Features

- **Share your PC audio:** stream all system audio or choose individual applications.
- **Control the shared mix:** adjust the host's stream volume independently of the volume you hear on your own PC.
- **Listener volume control:** each listener controls their own playback level, from muted to 500%.
- **Live listening sessions:** invite friends with an eight-character session code.
- **Direct peer-to-peer audio:** audio is sent directly from the host to listeners over UDP.
- **Encrypted connections:** session key negotiation uses P-256 ECDH and HKDF, with audio packets protected by AES-256-GCM.
- **Opus audio:** captured audio is encoded for efficient network streaming.
- **Self-host the coordination server:** run the signalling and STUN services on a Windows PC, or let friends use your server to host their own sessions.

## UI preview

Screenshots of the Listen Together desktop app will appear here.

<!--
To add screenshots:
1. Create the docs/images/ folder if it does not exist.
2. Add your screenshots using the filenames below, or update the image paths.
3. Commit the image files to the repository.

Suggested filenames:
- ui-home.png
- ui-host-session.png
- ui-audio-selection.png
- ui-listener.png
-->

| Home screen | Hosting a session |
|---|---|
| ![Listen Together home screen](<img width="1920" height="1032" alt="image" src="https://github.com/user-attachments/assets/3c27226c-4eb8-4353-9118-85acb6bf04bc" />
) | ![Listen Together hosting screen](<img width="1920" height="1032" alt="image" src="https://github.com/user-attachments/assets/b8ecf826-7ac7-4228-b081-1a8c37e65506" />
) |

| Audio source selection | Listener screen |
|---|---|
| ![Audio source selection](<img width="1920" height="1032" alt="image" src="https://github.com/user-attachments/assets/f2d9d9f0-10b4-474c-ae2d-c8078a2e4a41" />
) | ![Listener screen](<img width="1920" height="1032" alt="image" src="https://github.com/user-attachments/assets/9fe19e4f-5938-468b-9c90-a8922493fc83" />
) |

## Download

Go to the [GitHub Releases](https://github.com/kadhimalquzweeni/ListenTogether/releases) page and download **Listen Together.exe** from the latest release.

The release is distributed as a single Windows executable. It includes the desktop app and the Windows home-server payload.

### Windows security warning

The executable is currently unsigned. Windows SmartScreen may show an *unrecognised app* warning when you first run it. Only run it if you downloaded it from this repository's official Releases page and are comfortable trusting the publisher.

## Getting started

### Join a session

1. Download and open **Listen Together.exe**.
2. Enter the server address supplied by the person hosting the session.
3. Enter your display name and the session invite code, or use **Paste invite details** if the host sent you the combined invite text.
4. Select **Join session**.
5. Adjust your listener volume to a comfortable level.

### Create a session

To create a session, you need a reachable signalling/STUN server. You can run your own server by following the [Windows home-server hosting guide](docs/HOME_PC_HOSTING.md), or use a server address supplied by someone you trust.

1. Open Listen Together and enter the server address.
2. Select **Create session**.
3. Choose **All system audio** or **Selected applications**.
4. Adjust the shared master volume and select **Start sharing**.
5. Send the invite details to the people you want to listen.

The host's shared volume changes the level sent to listeners; it does not change the volume of the host's own desktop audio.

## Hosting the server

The signalling and STUN services can run on your own Windows PC. This requires a public IPv4 address, router port forwarding, and Caddy 2.10 or later to provide HTTPS.

See **[Host Listen Together on a Windows home PC](docs/HOME_PC_HOSTING.md)** for the full setup, firewall and router instructions, diagnostics, and troubleshooting.

You can also let a friend create and host their own audio session through your server. Your PC provides signalling and STUN only; your friend's audio is sent directly to their listeners. Your server PC must remain online while the session is in use.

## How connections work

- **Signalling:** SignalR coordinates sessions and exchanges connection information and key-negotiation messages.
- **STUN:** helps peers discover their public network mappings so they can attempt a direct connection.
- **Audio:** travels directly from the sharing PC to each listener over encrypted UDP.
- **No audio relay:** the signalling/STUN server does not forward or relay audio. If a direct peer-to-peer connection cannot be established, the app reports the connection failure rather than falling back to a relay.

Direct connectivity depends on the networks and firewalls used by the host and listeners. Some restrictive NAT or firewall configurations may prevent a direct connection.

## Requirements

- Windows 10 or Windows 11, 64-bit.
- An internet connection.
- A server address and session invite code to join a session.
- To host your own coordination server: public IPv4 connectivity, router access, and Caddy 2.10 or later.

Listeners do not need to install Docker, a VPN, or server software.

## Project structure

| Directory | Purpose |
|---|---|
| `ListenTogether.App/` | Windows desktop application (WPF) |
| `ListenTogether.Core/` | Core audio, session, and networking abstractions |
| `ListenTogether.Infrastructure/` | Audio and infrastructure implementations |
| `ListenTogether.Server/` | ASP.NET Core signalling and STUN server |
| `ListenTogether.Tests/` | Automated tests |
| `deploy/` | Deployment and Caddy configuration |
| `docs/` | Hosting and project documentation |
| `scripts/` | Build, publishing, and home-server scripts |

## Building from source

### Prerequisites

- .NET 10 SDK
- Windows 10/11 x64 for building and running the WPF desktop app

### Build and test

From the repository root, run:

```powershell
dotnet restore ListenTogether.slnx
dotnet build ListenTogether.slnx -c Release --no-restore
dotnet test ListenTogether.slnx -c Release --no-build
```

To publish the Windows desktop executable, use the repository publishing script:

```powershell
.\\scripts\\publish-windows.ps1
```

## Current limitations

- Audio streaming uses direct IPv4 UDP connections; there is no relay fallback.
- NAT and firewall behaviour varies, so direct connections are not guaranteed on every network.
- Hosting from a home PC requires that PC and its internet connection to remain online.
- The self-hosted server keeps active session state in memory; restarting it ends active sessions.
- The home-server HTTPS certificate is short-lived and must be renewed by Caddy.

## Contributing

Issues and suggestions are welcome through the [GitHub issue tracker](https://github.com/kadhimalquzweeni/ListenTogether/issues).

---

**Listen Together** is developed by [Kadhim Al-Quzweeni](https://github.com/kadhimalquzweeni).
