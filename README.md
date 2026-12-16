# UBC Okanagan Campus VR Experience

*An immersive exploration of student clubs and campus life at UBC Okanagan*

## Overview

This project is a virtual reality (VR) campus experience developed in Unity, inspired by student life and campus clubs at UBC Okanagan (UBCO). Players take on the role of a new student, freely explore the campus, participate in club activities, and gradually build their own campus memories.

The experience combines immersive storytelling, interactive tutorials, and club activities to introduce campus life through active participation. As players explore the campus, their initially sparse student room gradually becomes more furnished and welcoming, turning their experiences into visible personal memories.

## Gameplay Flow

**Initial Room → Interactive Journal → Courtyard Tutorial → Club Exploration → Return to Room**

### Initial Room

Learn basic VR controls, explore the student room, and enter the campus through an interactive journal.

### Courtyard Tutorial

Review movement controls, discover the five clubs, and learn how to use the campus menu.

### Club Exploration

Explore the campus freely, participate in club activities, and track your progress.

### Return to Room

Return to the student room and discover new decorations, souvenirs, and changes in background music as club activities are completed.

## Interactive Experiences

The project includes six main experience modules: an initial room that provides storytelling and progress feedback, and five campus clubs with distinct interactive activities.

### Initial Room

The initial room serves as both the starting point of the story and the personal space players return to after exploring the campus. Players can pick up and open an interactive journal, turn its pages, read the story, and interact with a campus photograph to trigger an immersive scene transition.

As players complete club activities, furniture, souvenirs, and photographs gradually appear. Lighting and background music also change with exploration progress, allowing players to see how their campus experiences transform their personal space.

<p align="center">
  <img width="48%" alt="Initial room before exploration" src="https://github.com/user-attachments/assets/b059f6a5-e763-4dae-9d72-ee3fc443b046" />
  <img width="48%" alt="Student room after exploration" src="https://github.com/user-attachments/assets/f93c64cc-4dd5-43c1-9a8e-b493591d9a16" />
</p>
<p align="center"><em>The room before (left) and after (right) campus exploration.</em></p>

### Cornhole Club

Players grab beanbags and throw them toward a cornhole board using natural hand movements. Physics-based interactions allow throwing direction, force, and release timing to influence the trajectory of each beanbag. Real-time scoring helps players adjust their throwing technique.

**Completion requirement:** Land 4 beanbags in the target hole. Players can continue playing to achieve a higher score after completing the activity.

<p align="center">
  <img width="65%" alt="Cornhole Club gameplay" src="https://github.com/user-attachments/assets/cf72ddd9-018e-4c77-a0da-257ae32a663a" />
</p>

### Table Tennis Club

Players use a virtual paddle to play against an AI opponent. Pressing the A button initiates a serve from the opponent, and players swing their controller to return the ball. The system tracks successful returns, misses, and the longest rally, providing real-time performance feedback.

**Completion requirement:** Successfully return the ball to the opponent's side 5 times. Players can continue playing afterward.

<p align="center">
  <img width="65%" alt="Table Tennis Club gameplay" src="https://github.com/user-attachments/assets/ea1d2d5d-5e20-41a3-a9bf-338c56d64136" />
</p>

### Archery Club

Players operate a virtual bow using both hands to draw, aim, and release arrows. Points are awarded according to the area of the target hit by each arrow. Individual shot results and cumulative scores provide feedback to help players improve their technique.

**Completion requirement:** Earn a total of 15 points. Players can continue shooting after completing the activity.

<p align="center">
  <img width="65%" alt="Archery Club gameplay" src="https://github.com/user-attachments/assets/45fbaddf-4e67-4f74-841c-07b17f0dd257" />
</p>

### UBCO Motorsport

Players explore a virtual race car exhibition, examining the vehicle up close and selecting individual components through ray-based interaction to view technical information. The exhibition features an automatically rotating display platform and adjustable lighting, allowing players to inspect the vehicle from different angles.

Players can also enter a virtual cockpit and experience throttle and brake controls from the driver's perspective. The right Trigger controls the throttle, while the left Trigger controls the brake. Dashboard indicators and engine sounds respond to player input in real time. This feature is an interactive cockpit simulation rather than a full racing game.

**Completion requirement:** View the information for all 6 vehicle components and close the final information panel.

<p align="center">
  <img width="65%" alt="UBCO Motorsport race car exhibition" src="https://github.com/user-attachments/assets/d3a260ef-1605-42e6-ad5a-9d40014e1206" />
</p>

**Gameplay Video:** [Watch the UBCO Motorsport demonstration on YouTube](https://youtu.be/0djLDs0xMyQ)

### UBCO Ice Cream Club

Players create customized desserts at a virtual ice cream stand. They begin by selecting a cone or cup, then use an ice cream scoop to combine different flavors, with up to three scoops per serving. Players can add toppings by turning over and shaking topping containers, as well as picking up fruit and other decorations.

Completed ice creams are placed in available spaces on the display counter. A dedicated step-by-step tutorial guides players through the activity. The X button on the left controller reopens the tutorial, and the Y button closes it.

**Completion requirement:** Prepare 3 ice creams and place them on the display counter.

<p align="center">
  <img width="65%" alt="UBCO Ice Cream Club preparation station" src="https://github.com/user-attachments/assets/577a0834-bed9-4af9-9918-583912334388" />
</p>

**Gameplay Video:** [Watch the UBCO Ice Cream Club demonstration on YouTube](https://youtu.be/AFiyxpk5hUk)

*Image note: Some room and club images were edited from Unity scene screenshots using AI-assisted cleanup and brightness adjustments. Minor details may differ from the actual in-game visuals.*

## Controls

| Controller | Input | Action |
| :--- | :--- | :--- |
| Left | Thumbstick | Snap turn left or right |
| Right | Thumbstick | Push forward to aim at a teleport destination, then release to teleport |
| Both | Trigger | Activate interaction rays and aim at targets |
| Both | Grip | Grab and release objects, and confirm certain ray-based interactions |
| Right | A | Initiate a table tennis serve or enter and exit the Motorsport cockpit |
| Right | B | Advance tutorials, confirm activities, or close completion panels |
| Left | Menu | Open or close the campus menu |
| Left | X | Open the Ice Cream Club tutorial |
| Left | Y | Close the Ice Cream Club tutorial |

Some buttons have activity-specific functions, such as throttle and brake controls in the Motorsport cockpit. Follow the in-game instructions for each activity.

## Development Environment

**Unity 6 (`6000.6.2f1`)**

## Credits & References

The following table lists the background music and sound effects whose sources have been confirmed. We thank the creators of these assets.

| Module / Usage | Asset | Creator | Source / License |
| :--- | :--- | :--- | :--- |
| Motorsport · Background music | [Futuristic Tech Electronic Music](https://pixabay.com/music/electronic-futuristic-tech-electronic-music-348040/) | Tunetank | Pixabay Content License |
| Ice Cream · Background music | [Cheerful Piano](https://pixabay.com/music/solo-piano-cheerful-piano-145697/) | Universfield | Pixabay Content License |
| Motorsport · Engine loop sound effects | [Racing Car Engine Sound Loops](https://opengameart.org/content/racing-car-engine-sound-loops) | domasx2 | OpenGameArt / CC0 |
| Motorsport · Throttle sound effect | [Car Throttle Static](https://pixabay.com/sound-effects/film-special-effects-car-throttle-static-337873/) | TanwerAman | Pixabay Content License |
| Motorsport · UI sound effect | [Soft App Button Tap Sound #2](https://pixabay.com/sound-effects/technology-soft-app-button-tap-sound-2-547872/) | Vadim_Makes_Sound | Pixabay Content License |
| Motorsport · UI sound effect | [Soft App Button Tap Sound #5](https://pixabay.com/sound-effects/film-special-effects-soft-app-button-tap-sound-5-547873/) | Vadim_Makes_Sound | Pixabay Content License |

License terms: [Pixabay Content License](https://pixabay.com/service/license-summary/) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Use and redistribution of assets must comply with their respective license terms.
