# Security

## Reporting a vulnerability

Please do not open a public issue for a vulnerability. [Report it privately on GitHub](https://github.com/maki-chan/mc3000-recharged/security/advisories/new) instead. Only the maintainer can read the report. Please include:

- the version and the operating system
- what an attacker could do, and what they need for it
- the steps to reproduce it, with the simulated charger if possible

This is a project of one person in their spare time, so there is no guaranteed time for an answer. Please wait for a fix before you publish the details.

Only the latest release, including pre-releases, and `main` get security fixes.

## Problems with charging

A program that sends wrong values to the charger, or allows values outside the limits of a battery type, is dangerous even without an attacker. Report this as a [normal bug](https://github.com/maki-chan/mc3000-recharged/issues/new/choose), so that other users see the warning. **If a battery gets unusually hot, swells or leaks, stop the charger and deal with the battery first.**

Vulnerabilities in the firmware of the charger or in the official software are not part of this project. Please report them to SkyRC.
