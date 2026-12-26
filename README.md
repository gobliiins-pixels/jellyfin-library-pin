# Library PIN

A Jellyfin server plugin for locking selected libraries through server-side user permissions.

**Compatibility:** Built for Jellyfin 12.1. Runtime operation has been verified on Jellyfin 12.1 and 12.4. Source compilation also succeeds against Jellyfin 12.4. The administrator changes the global lock state from the web dashboard with a PIN.

## Installation

In Jellyfin, open **Dashboard → Plugins → Repositories**, add a repository with this URL:

```
https://github.com/gobliiins-pixels/jellyfin-library-pin/releases/latest/download/manifest.json
```

Open the catalog, install **Library PIN**, and restart Jellyfin.

## Usage

Open the plugin settings in the web dashboard. Set a 4–12 digit PIN, select libraries and save. Use the PIN to enable or disable the lock. All accounts, including administrators, are affected. The dashboard remains accessible. Switching does not require a restart. Clients may need to refresh their views.

The settings panel supports English and European Portuguese. It defaults to the browser language and includes a language selector. The virtual locked item currently uses Portuguese text.

## Security and recovery

Back up the server before installing. The plugin restores the previous library permissions when unlocked. Do not edit user library permissions or uninstall the plugin while locked. Existing playback and direct stream URLs may remain accessible depending on the server configuration. The plugin is not a security boundary against server administrators. Test direct playback and use a separate secured server for confidential content. If the PIN is lost, an administrator can restore permissions manually using the saved configuration snapshots.

## Development and releases

Install the .NET 10 SDK and Python 3. Run `dotnet build -c Release`, then `python scripts/package.py`. The output is in `dist/`.

For a new release, update the version in `meta.json` and `LibraryPin.csproj`, commit the changes, then publish a GitHub release with a matching tag, for example `v1.0.3.0`. GitHub Actions builds the plugin and uploads the ZIP and manifest to the release. Check the Actions run and release before distributing an update.

---

# Português

Plugin para Jellyfin que bloqueia bibliotecas selecionadas através das permissões do servidor.

**Compatibilidade:** Criado para Jellyfin 12.1. O funcionamento foi validado em servidores Jellyfin 12.1 e 12.4. O código também compila com as bibliotecas do Jellyfin 12.4. No painel web, introduz o PIN e ativa ou desativa o bloqueio global. A configuração está disponível em português europeu e inglês. O item virtual bloqueado mantém o texto em português.

Para instalar, adiciona o endereço acima em **Painel de controlo → Plugins → Repositórios**, instala pelo catálogo e reinicia o Jellyfin. Nas atualizações, consulta o catálogo e reinicia se o Jellyfin o solicitar.

As limitações de segurança descritas acima também se aplicam. A reprodução já iniciada e os endereços diretos podem continuar acessíveis. Não desinstales o plugin enquanto estiver bloqueado.

## License / Licença

GNU General Public License v3.0 (GPL-3.0-only). See [LICENSE](LICENSE).
