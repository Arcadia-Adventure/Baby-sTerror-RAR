fastlane documentation
----

# Installation

Make sure you have the latest version of the Xcode command line tools installed:

```sh
xcode-select --install
```

For _fastlane_ installation instructions, see [Installing _fastlane_](https://docs.fastlane.tools/#installing-fastlane)

# Available Actions

## Android

### android check

```sh
[bundle exec] fastlane android check
```

Check the build and its release notes. Offline, uploads nothing

### android status

```sh
[bundle exec] fastlane android status
```

Show what is on each Google Play track. Changes nothing

### android internal

```sh
[bundle exec] fastlane android internal
```

Upload the build to internal testing. Testers get it right away

### android to_production

```sh
[bundle exec] fastlane android to_production
```

Put a build from internal testing into a production draft: fastlane to_production code:44

### android release

```sh
[bundle exec] fastlane android release
```

Upload the build straight to a production draft

### android icon

```sh
[bundle exec] fastlane android icon
```

Replace the store listing icon. Goes live after Google's review

### android listing

```sh
[bundle exec] fastlane android listing
```

Update the title and descriptions in every language folder

### android pictures

```sh
[bundle exec] fastlane android pictures
```

Replace the store screenshots and the feature graphic

----

This README.md is auto-generated and will be re-generated every time [_fastlane_](https://fastlane.tools) is run.

More information about _fastlane_ can be found on [fastlane.tools](https://fastlane.tools).

The documentation of _fastlane_ can be found on [docs.fastlane.tools](https://docs.fastlane.tools).
