# Offline Desktop installer for Windows x64

**Status:** built; checked by an isolated install on the current machine

## Goal and scope

A separate installer of the current Avalonia Desktop for work with a local SQLite database only, without sign-in or server. The ordinary server build and its installer stay available. The offline package does not check for network updates. Synchronization, signing, automatic updates and other platforms are out of scope.

The application and installer are named Vocabulary Trainer. The technical AppId and the former offline install folder are kept so that an existing installation is recognized on update.

## Criteria

- [ ] A self-contained win-x64 package installs for the current user without installed .NET; it has its own identifier, folder and shortcuts.
- [x] The package opens local mode even if earlier settings chose the server; there is no way to sign-in and no network update check.
- [ ] Reinstall updates files; uninstall does not delete the database, settings or the user's copies. The safety of a test database was checked separately; settings and copies were not checked on uninstall.
- [x] The build and available checks were done on the current machine; the owner cancelled the check on a clean Windows. Unchecked conditions are stated explicitly.

## Plan and check

A marker in the publish folder selects only the local source in Desktop; a separate Inno Setup build script adds it. The existing `ModeHost` forbids switching to the server when `CanUseServer = false`. Check mode selection with tests, publish self-contained, build the installer, check isolated install and uninstall when the tools are available. The API and data schema do not change.

## Result

`tools/desktop-offline-installer/build.ps1` built self-contained win-x64 and installer 0.9.0. Ten `LocalModeTests` passed. A test package with its own AppId was installed and reinstalled into a separate folder and started with test data and a server-mode setting: a local database was created and the choice changed to local. After uninstall the hash of the closed database file had not changed.

The interactive wizard was also checked on the current machine: choosing folder and shortcuts, install and start. When updating a running test instance the installer offered to close the application; automatic closing and install worked, version 0.9.1 was registered, and the application started and closed normally after the update. Test packages 0.9.0 and 0.9.1 differed in installer version but contained the same application files; on 2027-01-02 a separate test AppId was installed from the older publish and updated from a newer publish; the UI assembly changed and its SHA-256 matched the new package. A separately located test database retained its hash through reinstallation and uninstall. Disconnected network and a start without installed .NET and administrator rights were not checked. The installer is not signed. Inno Setup 6.7.4 used is licensed for non-commercial use; check the applicable terms before commercial distribution.

After these checks the name was corrected to Vocabulary Trainer and the table redrawn; the package was rebuilt. The interactive wizard with the new name was not checked separately.
