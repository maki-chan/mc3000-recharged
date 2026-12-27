# Contributing to MC3000 Recharged

Thanks for your interest in improving MC3000 Recharged, an unofficial, open-source app for the SkyRC MC3000 battery charger. This project is not affiliated with SkyRC.

## Reporting bugs

Search the existing issues first. If your problem is new, open an issue with steps to reproduce it, what you expected and what happened instead. Please include:

- the app version or commit
- your operating system and its version
- the charger's firmware version
- the battery type (for example LiIon, NiMH or LTO) and the charging mode

## Suggesting features

Open an issue and discuss the idea before you write code. This avoids work on changes that do not fit the project. Small fixes can go straight to a pull request.

## Pull requests

- Keep each pull request to a single topic.
- Write clear commit messages that say what changed and why.
- Add or update tests where possible, and make sure `dotnet test` passes.
- Describe how you tested the change.

## Signed commits

All commits must be signed and show as "Verified" on GitHub. GPG, SSH and S/MIME signatures are all fine. See GitHub's guide on [signing commits](https://docs.github.com/en/authentication/managing-commit-signature-verification/signing-commits).

## Use of AI

AI tools are welcome, as long as their use is transparent:

- Name the AI tool in a `Co-Authored-By` line in every commit it helped to create.
- Read, understand and test everything before you submit it. You are responsible for your contribution, not the tool.

## Charging safety

Wrong charging values can damage batteries and cause fires. Changes that affect charging values, limits or commands sent to the charger must:

- validate every value against the limits for the battery type before it is sent
- include tests for those limits
- state in the pull request whether the change was tested on a real charger, and with which firmware version

Firmware updates are out of scope. Please do not add commands that write firmware to the charger.

## License

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
