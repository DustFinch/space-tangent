# Watch a solar eclipse

Open **Observing → Eclipses**. The first example is **8 April 2024 in Dallas**. Choose **Find eclipse**, then a contact or **Watch · 2 min**. The camera moves to the Earth site and points at the Sun; a clear-sky close-up uses the physical angular sizes of both discs.

The two-minute presentation accelerates the long partial phases and slows down during totality. The contact buttons and slider seek the calculated physical epochs. **Pause** or **Esc** stops guided playback. Contact times are labelled **UTC**; Dallas local civil time was different. The regular simulation playback rate is retained.

Choose **New York** to see a partial eclipse on the same date, or **This view's Earth site** to use a place selected under **Observing → Location**. Other dates can be entered as `YYYY-MM-DD`; a date outside the installed ephemeris or without a visible local eclipse is reported explicitly. This panel currently uses UTC dates from 1972 onward.

The toolbar's clock switch still applies: independent views retain their own epochs and cameras, while synchronized clocks move together. Calculation alone does not move a camera. Opening a contact sets up the active ground view, disables its clouds for the demonstration and uses the existing scenario fields; it does not change the native scene version. Saved cameras and ΔT survive reopening and add-on reload. Recalculate contacts after changing the data, ΔT, date, place or active view.

The photosphere and lunar silhouette use the loaded ephemeris and physical radii. Display magnification is suppressed near the Sun so an enlarged display Moon cannot manufacture an eclipse. Photospheric granulation, radial streamers, prominences and the warm horizon at totality are illustrative. The corona fades with the remaining crescent independently of zoom and playback speed. Atmospheric scattering retains the existing eclipse-shadow calculation.

The local contact finder includes light-time corrections and its existing geometric/horizon assumptions. This is a visual observing workflow, not an observatory prediction service. The [NASA April 2024 city table](https://science.nasa.gov/eclipses/future-eclipses/eclipse-2024/where-when/) supplies an independent Dallas reference: maximum around 13:42 CDT, with a total phase lasting roughly four minutes.

The inactive-desktop GPU regression exercises the panel through input events, checks actual photosphere occultation and corona pixels, checks the warm horizon and compares orbital shadow brightness against the same view with surface occultation disabled, compares total Dallas and partial New York, pauses and cancels playback, and verifies an independent real Jason-1 view, scene restore and add-on reload.
