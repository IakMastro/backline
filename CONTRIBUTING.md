# Contributing to Backline

Thanks for your interest! Backline is a small personal project, so please open an issue before you start on anything bigger than a small fix.

This page covers the whole repository. Each part also has its own guide:

- [API](api/CONTRIBUTING.md)
- [Import tool](tools/import/CONTRIBUTING.md)

## Making a change

1. Create a branch from `main`.
2. Make the change, with tests and updated docs.
3. Add it to the right changelog: the one of the part you changed, or the [root changelog](CHANGELOG.md) for CI, Compose and other shared things.
4. Open a pull request to `main`. Say what changed, why, and how you tested it.

Keep a pull request to one topic. It's squash-merged, so its title becomes the commit message on `main`.

Write titles and commit messages as an instruction, such as `Add a filter for the concert year`. Dependabot's own start with `deps:`.

## Checks

Every pull request runs CI (formatting, build, tests) and CodeQL. Both should pass before merging. GitHub Actions are pinned to a full commit hash, with the version in a comment. Dependabot keeps them up to date.

## Keep private things out

The repository is public, and git remembers everything.

- **No secrets.** Local passwords go in `deploy/.env` (ignored by git) or in user secrets. The import tool's settings go in `tools/import/.env`, also ignored, and its Google key stays outside the repository.
- **No real personal data.** Use made-up concerts, collections and users in tests and examples.

## Security problems

Please don't describe a security problem in a public issue. Open an issue that only asks for a private way to get in touch, without any details.

## Licence

By contributing, you agree that your work is published under the [AGPL-3.0](LICENSE), like the rest of the project.
