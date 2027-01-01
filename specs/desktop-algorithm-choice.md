# Choosing a deck algorithm with explanations

**Status:** implemented

**Updated:** 2026-12-29

## Problem and goal

In the deck window the algorithm was picked from a list of names, which did not show the difference between them. The list is replaced by a window where every algorithm has an explanation.

## Decisions and criteria

- [x] The window of a new or existing deck shows the chosen algorithm and its explanation; clicking it opens the choice window.
- [x] Clicking an algorithm chooses it and closes the choice window; "Cancel" and Escape change nothing.
- [x] Explanations in four languages come from `AlgorithmPresentation`; for an unknown algorithm the server description is shown.
- The deck is still saved only by the button of the deck window. WinForms does not change.

## Verification

`Desktop.Tests` opens the window, chooses SM-2 and cancels the choice without showing a window on screen; the look was checked on a snapshot. Not checked by hand in a live window.
