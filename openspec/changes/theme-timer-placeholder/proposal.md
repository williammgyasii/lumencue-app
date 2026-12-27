# Timer placeholder in themes

**Story:** As the operator, I want to place a timer box in a theme, so that a countdown can run on screen
while scripture or lyrics stay live under it.

## Today

A timer is a slide (`Slide.Countdown`). Starting one replaces whatever is live, so scripture and a timer
can't be on screen together.

## Decisions (William, 2026-12-18)

- **One timer** at a time.
- **The congregation sees it**: it renders on every screen whose live theme has a Timer box.
- **At zero it disappears.** No "0:00" hold, no count-up past zero.

## Cast

- Ama starts a 3-minute prayer timer, then puts John 3:16 live: the verse fills the body box and "2:41"
  ticks in the theme's Timer box.
- Kofi's theme has no Timer box: the timer shows full screen, as it does today.
- The timer reaches zero mid-verse: the Timer box goes empty, the verse stays.
- Ama presses **Stop timer** at 1:10: the box empties at once.

## Rules

- The timer runs on its own, apart from the slide feed; changing slides never resets it.
- A theme with no Timer box shows the timer full screen (today's behaviour).
- At zero, or on Stop, the timer leaves every screen.

## Questions

- None open.
