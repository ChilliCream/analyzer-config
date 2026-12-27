# AGENTS.md

This file provides guidance to coding agents when working with this repository.

## Resource strings

- The build generates the resource class of each `.resx` file under `src/` into `obj/`. Edit only the `.resx` file; there is no `.Designer.cs` file to add or commit.
- Insert a new entry where its name sorts by character code, ignoring case, so `_` sorts after letters: the build fails when the entries of a `.resx` file are out of order.

## Testing

- Test naming: `Method_Should_Outcome_When_Condition`.
- Use the AAA section marker style. Each section starts with a single-line comment, and the test name documents intent:

  ```csharp
  // arrange
  ... arrange code ...

  // act
  ... act code ...

  // assert
  ... assert code ...
  ```

- A call that acts and asserts in one step, such as an analyzer verifier, goes under a single `// act & assert` comment.
