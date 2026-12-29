# SVLL IT Support Workstation v1.6.5

## Highlights
1. **Simple, Customizable Remote Web Panel with Master Admin & Device Lock (`SvllRelayServer`)**
   - Clean, beginner-friendly 4-tab web panel (**Computers & Remote Access**, **Help Tickets**, **Master Admin & Customize**, **Remove User & Uninstall Agent**).
   - **Master Admin & Sub-User RBAC**: One Master Admin (`Admin`) can create, enable/disable, edit, or delete sub-users (`Operator` / `Viewer`) with per-user permissions (`CanRemoteControl`, `CanEditDevices`, `CanManageTickets`, `AllowedBranches`).
   - **Admin Device Locking**: Master Admin can lock any workstation (using Master Admin password or a custom device lock password). Locked devices hide remote access credentials from sub-users and require password verification before access or unlock.
   - **Customizable Panel UI**: Customize panel title, subtitle, default dark/light theme, auto-refresh interval, compact card view, and deployment banner directly from the Master Admin tab.

2. **Neon Agent Windows Service Naming (`services.msc`)**
   - Renamed Windows Service display name cleanly to **`Neon Agent`** (`NeonAgent`) and transport service display name to **`Neon Agent Engine`** (`Mesh Agent` internal key kept intact for transport binary compatibility) across agent service registration, installers, and firewall rules (`Neon Agent`).

3. **Dedicated Remote Agent Removal & Permanent Self-Uninstall Panel**
   - Added a separate **Remove User & Uninstall Agent** tab restricted to Master Admin with **Master Admin password verification**.
   - Instructs the target PC's `Neon Agent` (`LocalSystem`) service to terminate workstation processes, uninstall services (`NeonAgent`, `Mesh Agent`, `SvllAgent`, `AegisMeshAgent`), remove all SVLL scheduled tasks/startup registry keys/firewall rules/files, and block the hostname from re-appearing on the fleet panel unless explicitly allowed by Master Admin (`Allow Re-Install`).

## Install / Upgrade (1-Click PowerShell)
- **User Edition**: `irm https://dt-asta.tail1b7972.ts.net:8443/u | iex` (or LAN `irm http://192.168.10.222:5000/u | iex`)
- **Admin Edition**: `irm https://dt-asta.tail1b7972.ts.net:8443/a | iex` (or LAN `irm http://192.168.10.222:5000/a | iex`)
