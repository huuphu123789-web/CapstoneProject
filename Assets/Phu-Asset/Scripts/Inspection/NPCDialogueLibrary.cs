using System.Globalization;
using System.Text;

/// <summary>
/// Thư viện 36 bộ lời thoại & thư mục giọng nói (.wav) hoàn toàn riêng biệt cho tất cả 36 NPC
/// trong Assets/Phu-Asset/Prefabs/NPC (bao gồm 10 NPC gốc, 11 NPC Cameracheck, Vo Van Nam và 14 NPC Normal mới).
/// </summary>
public static class NPCDialogueLibrary
{
    public struct DialoguePack
    {
        public string[] keywords;
        public string voiceFolder;
        public string arrive;
        public string[] defense;
        public string approved;
        public string denied;
    }

    private static DialoguePack[] _cachedPacks;

    public static DialoguePack[] GetAllPacks()
    {
        if (_cachedPacks != null) return _cachedPacks;

        _cachedPacks = new DialoguePack[]
        {
            // 01. Victor Jean Mercier (Normal)
            new DialoguePack
            {
                keywords = new[] { "victor jean mercier", "victor" },
                voiceFolder = "Set_01_Victor",
                arrive = "Evening, officer. My patrol truck broke down two miles back. Here are my clearance papers.",
                defense = new[]
                {
                    "My hands are shaking from the frost, not from infection. Check the seal on my ID.",
                    "The radio tower went dead an hour ago. I walked straight along the main road.",
                    "I have served at Sector Four for three winters. You can verify my serial number.",
                    "Please hurry, the mist is thickening behind the treeline."
                },
                approved = "Appreciate it, officer. Stay sharp at the post tonight.",
                denied = "Wait—my papers are genuine! You are locking me out here in the fog!"
            },
            // 02. Trinh Hoang Long (SpinningLegs)
            new DialoguePack
            {
                keywords = new[] { "trinh hoang long", "spinninglegs", "spinning" },
                voiceFolder = "Set_02_SpinningLegs",
                arrive = "Reporting for entry, sentinel. Stand still... my knees are merely stiff from the march.",
                defense = new[]
                {
                    "Do not look down at my boots. The mud makes every step feel... twisted.",
                    "Every stamp on that folder is regulation. Why are you hesitating?",
                    "A soldier does not flinch when his joints turn a little further than usual.",
                    "Open the barrier now. The night air makes my legs restless."
                },
                approved = "Wise decision... I will walk right through.",
                denied = "You noticed the legs, didn't you? Big mistake!"
            },
            // 03. Tran Quoc Hung (Crawler)
            new DialoguePack
            {
                keywords = new[] { "tran quoc hung", "crawler" },
                voiceFolder = "Set_03_Crawler",
                arrive = "Psst... officer... keep the spotlight low. Something crawled beside me in the ditch.",
                defense = new[]
                {
                    "I am fine, I just prefer staying close to the ground where they cannot see me.",
                    "Check the pass key quickly, please... the glass between us feels so thin.",
                    "Did you hear scratching behind your booth? No? Must be the wind...",
                    "Let me inside before I have to climb over the fence myself."
                },
                approved = "Good... stay right where you are, officer.",
                denied = "Don't turn your back on the booth... I'll find another way in!"
            },
            // 04. Le Van Dat (DogBark)
            new DialoguePack
            {
                keywords = new[] { "le van dat", "dogbark" },
                voiceFolder = "Set_04_DogBark",
                arrive = "Hello there! Mind telling your guard dog to settle down? I only came from the supply road.",
                defense = new[]
                {
                    "Dogs always bark at strangers in the dark. It doesn't mean anything is wrong with me!",
                    "Look at my documents, not the hound! I smell like campfire smoke, that's all.",
                    "Seriously, why is it staring at me like that? Just scan my card already.",
                    "I swear I am clean—your dog is just spooked by the forest!"
                },
                approved = "Ha! See? Told you the mutt was overreacting. Thanks, officer!",
                denied = "Shut that dog up!! You shouldn't have trusted a beast over me!"
            },
            // 05. Pham Minh Tuan (Glitch)
            new DialoguePack
            {
                keywords = new[] { "pham minh tuan", "glitch" },
                voiceFolder = "Set_05_Glitch",
                arrive = "Off-officer... requesting gate—gate clearance. Signal is... I mean, my voice is fine.",
                defense = new[]
                {
                    "Why does the booth light keep flickering? I am standing—standing completely still.",
                    "Read the ID again. Every line is—is—is synchronized with central command.",
                    "Don't blink, officer. People get nervous when I move between frames.",
                    "Grant access now before the static gets louder."
                },
                approved = "Access... granted. Entering—entering perimeter.",
                denied = "Error... rejection not accepted! You cannot erase me!"
            },
            // 06. Nguyen Van An (Jumper)
            new DialoguePack
            {
                keywords = new[] { "nguyen van an", "jumper" },
                voiceFolder = "Set_06_Jumper",
                arrive = "Open the gate! Stop staring at the console and buzz me through right now!",
                defense = new[]
                {
                    "How long does it take to read two sheets of paper?! My heart is pounding out of my chest!",
                    "You think I walked all this way just to stand under your floodlight?",
                    "Keep your hand off that red switch, officer. I am warning you.",
                    "One more second of waiting and I am coming straight through that window!"
                },
                approved = "Finally! Should have opened it the moment I got here!",
                denied = "You hit deny?! You're dead, officer!!"
            },
            // 07. ETIENNE PIERRE GIRAR (Screamer)
            new DialoguePack
            {
                keywords = new[] { "etienne pierre girar", "etienne", "screamer" },
                voiceFolder = "Set_07_Screamer",
                arrive = "Good night, watchman. It is terribly quiet out here... almost too quiet for your ears.",
                defense = new[]
                {
                    "My papers are in order. Though I wonder if the glass can hold back a loud sound.",
                    "Do your speakers ever ring when someone stands this close to the booth?",
                    "Take your time reading my name. I am very patient... until my throat opens.",
                    "Approve my passage, and I promise not to wake the whole base."
                },
                approved = "How polite... enjoy the silence while it lasts.",
                denied = "Then cover your ears, watchman!"
            },
            // 08. Bui Hoang Viet (Boomer - Không nói chuyện, chỉ phát tiếng bom hẹn giờ bíp bíp)
            new DialoguePack
            {
                keywords = new[] { "bui hoang viet", "boomer" },
                voiceFolder = "",
                arrive = "*BEEP... BEEP... BEEP...*",
                defense = new[]
                {
                    "*BEEP... BEEP... BEEP...*",
                    "*BEEP—BEEP—BEEP...*",
                    "*TICK... TICK... BEEP...*",
                    "*BEEP! BEEP! BEEP!*"
                },
                approved = "*BEEP—BEEP—BEEP!*",
                denied = "*BEEP—BEEP—BEEP!*"
            },
            // 09. Vu Quang Huy (DetachedLimbs)
            new DialoguePack
            {
                keywords = new[] { "vu quang huy", "detached" },
                voiceFolder = "Set_09_Detached",
                arrive = "Evening, sir. I slid my papers through the slot—sorry if my grip looked awkward.",
                defense = new[]
                {
                    "My shoulders went numb an hour ago. Feels like my arms aren't even attached.",
                    "Please keep your eyes on the ID photo. Staring at my sleeves makes me uneasy.",
                    "Everything is still in one piece, officer. Mostly.",
                    "Just approve the pass so I can sit somewhere warm and pull myself together."
                },
                approved = "Much obliged... try not to mind anything I drop.",
                denied = "Fine! Keep the gate shut—pieces of me will still slip inside!"
            },
            // 10. Hoang Duc Anh (Floating)
            new DialoguePack
            {
                keywords = new[] { "hoang duc anh", "floating" },
                voiceFolder = "Set_10_Floating",
                arrive = "Officer... have you ever felt like the ground below this checkpoint isn't real?",
                defense = new[]
                {
                    "I feel so light tonight, like a single gust of wind could lift me over your roof.",
                    "Look closely at my surrender confirm. Nothing unusual—just ignore the height.",
                    "From up here, your guard booth looks awfully small and fragile.",
                    "Let me pass, or I might drift right past the wire anyway."
                },
                approved = "Lovely... I will float right in.",
                denied = "You think a locked gate can hold me to the earth?!"
            },
            // 11. Vo Van Nam (HeadSpin)
            new DialoguePack
            {
                keywords = new[] { "vo van nam", "headspin" },
                voiceFolder = "Set_11_VoVanNam",
                arrive = "Officer... don't mind my neck. I slept terribly in the ditch before reaching the gate.",
                defense = new[]
                {
                    "My head? It just aches from the cold wind. Check my papers and let me inside.",
                    "Stop staring at my shoulders... everything on my ID card matches, doesn't it?",
                    "Sometimes I look behind me without turning around... just a nervous habit.",
                    "Hurry up and press the green switch! My neck is starting to twist again!"
                },
                approved = "Heh... good eye, officer. You won't regret opening that gate.",
                denied = "No! You saw it spin, didn't you?! I'll snap this glass in half!"
            },
            // 12. Camille Moreau (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "camille moreau", "camille" },
                voiceFolder = "Set_12_CamilleMoreau",
                arrive = "Good evening, officer. Camille Moreau. I walked from the northern clinic—here are my papers.",
                defense = new[]
                {
                    "Why are you checking the monitor so closely? I am standing right in front of you.",
                    "The fog plays tricks on those old security cameras, you know. Look at my ID instead.",
                    "I treated refugees all week without a scratch. I am completely clean.",
                    "Please don't keep me waiting under this lamp. The glare hurts my eyes."
                },
                approved = "Merci, officer. I knew you would see reason.",
                denied = "Wait—what did you see on that camera?! That isn't me!"
            },
            // 13. Emily Carter (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "emily carter", "emily" },
                voiceFolder = "Set_13_EmilyCarter",
                arrive = "Hi, officer! Emily Carter. I barely made it past the ridge before dark. Papers are right here.",
                defense = new[]
                {
                    "Is something wrong with your screen? You keep glancing over at the console.",
                    "I swear I'm just exhausted. My pulse is only racing because I ran the last half mile.",
                    "My badge was stamped at the east checkpoint this morning. Everything is valid.",
                    "Please let me through, I can hear things moving behind the trees."
                },
                approved = "Thank goodness! I thought I'd be stuck out here all night.",
                denied = "No, wait! Don't trust that glitchy camera! I'm human!"
            },
            // 14. Élodie Laurent (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "elodie laurent", "elodie" },
                voiceFolder = "Set_14_ElodieLaurent",
                arrive = "Officer, please... Elodie Laurent. My convoy got separated in the mist. Here is my pass.",
                defense = new[]
                {
                    "Look at me through the glass, not through that dusty lens. I look normal, don't I?",
                    "My documents are dry and stamped. There is no reason to hold me here.",
                    "I haven't slept in two days, that's why I look pale. Please hurry.",
                    "If you leave me out here, whatever is in the fog will find me."
                },
                approved = "Thank you... I'll head straight to the shelter.",
                denied = "No! You looked at the feed! Leave me alone!"
            },
            // 15. Friedrich Schneider (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "friedrich schneider", "friedrich", "schneider" },
                voiceFolder = "Set_15_FriedrichSchneider",
                arrive = "Friedrich Schneider, logistics engineer. I have full clearance to enter this sector.",
                defense = new[]
                {
                    "Your equipment is outdated. Any distortion you see on that monitor is static.",
                    "Read the serial code on my surrender form. It was issued directly by headquarters.",
                    "I have no time for paranoid games, officer. Open the checkpoint.",
                    "Do you have any idea how cold it is out here? Finish your inspection."
                },
                approved = "Finally, someone who follows protocol. Good night.",
                denied = "Ridiculous! You dare reject me over a faulty camera?!"
            },
            // 16. Hans Becker (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "hans becker", "hans", "becker" },
                voiceFolder = "Set_16_HansBecker",
                arrive = "Evening, guard. Hans Becker. I was stationed at the supply depot until it fell.",
                defense = new[]
                {
                    "Everything checks out, right? My photo, my stamp—all clean.",
                    "Don't let the fog mess with your head. I'm flesh and blood, same as you.",
                    "I carried a heavy pack six miles to get here. Let a tired man inside.",
                    "Stop staring at the console and press the button already."
                },
                approved = "Much obliged, officer. Keep your rifle close.",
                denied = "Damn it! You spotted it on the monitor... fine!"
            },
            // 17. James Anderson (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "james anderson", "anderson" },
                voiceFolder = "Set_17_JamesAnderson",
                arrive = "Hello there, officer. James Anderson. Got my ID and clearance papers ready for you.",
                defense = new[]
                {
                    "I know everyone looks suspicious in this fog, mate, but I'm as human as they come.",
                    "Check the date on the stamp—signed off just three hours ago.",
                    "Wait, why are you checking the camera feed? Something behind me?",
                    "Come on, let me in before the mist swallows the whole road."
                },
                approved = "Cheers, officer. Really appreciate it.",
                denied = "Hey! You've got it all wrong! That camera's lying to you!"
            },
            // 18. Lukas Müller (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "lukas muller", "lukas", "muller" },
                voiceFolder = "Set_18_LukasMuller",
                arrive = "Officer, Lukas Muller here. I followed the road flares straight to your booth.",
                defense = new[]
                {
                    "Look closely at my papers—no smudges, no fakes. Everything is in order.",
                    "I'm freezing out here, my fingers are numb. Please don't drag this out.",
                    "Why do you keep looking away? Is there something on your radar?",
                    "Just verify my face and let me through the gate, please."
                },
                approved = "Thank you, officer. Stay safe out here.",
                denied = "No! Don't send me back into the dark! I'm telling the truth!"
            },
            // 19. Maximilian Weber (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "maximilian weber", "maximilian", "weber" },
                voiceFolder = "Set_19_MaximilianWeber",
                arrive = "Maximilian Weber. Field surveyor. I've been mapping the perimeter—here are my credentials.",
                defense = new[]
                {
                    "I've seen what's lurking beyond the fence. Trust me, I am not one of them.",
                    "Check the holographic seal on my ID. You can't forge that.",
                    "Your security camera must be picking up interference from the power lines.",
                    "Let me inside so I can file my report with Command."
                },
                approved = "Smart call, officer. Keep your eyes peeled.",
                denied = "You're making a grave error! Open this gate!"
            },
            // 20. Александр Волков (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "александр волков", "волков", "volkov", "aleksandr" },
                voiceFolder = "Set_20_AleksandrVolkov",
                arrive = "Guard. Aleksandr Volkov. I marched from the eastern relay—take my documents.",
                defense = new[]
                {
                    "I have survived six winters of this invasion. Do not insult me with suspicion.",
                    "Look at the stamp, look at my face. Everything matches.",
                    "Those cheap cameras always show ghosts in the fog. Ignore them.",
                    "Open the gate now. I am losing patience."
                },
                approved = "Good. A guard who knows his job.",
                denied = "Curse you and your cursed camera! You will regret this!"
            },
            // 21. Дмитрий Соколов (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "дмитрии соколов", "дмитрий соколов", "соколов", "sokolov", "dmitry" },
                voiceFolder = "Set_21_DmitrySokolov",
                arrive = "Officer, Dmitry Sokolov. My radio died two miles back. Here are my papers.",
                defense = new[]
                {
                    "Check whatever you need to check—my hands are steady, my papers are real.",
                    "I didn't come all this way through the mud just to be turned away.",
                    "Why are you staring at the monitor? There is nothing wrong with me.",
                    "Please, open the barrier before the temperature drops any further."
                },
                approved = "Spasibo, officer. Good luck on the rest of your watch.",
                denied = "Wait—no! You cannot leave me out here with those things!"
            },
            // 22. Михаил Морозов (Cameracheck)
            new DialoguePack
            {
                keywords = new[] { "михаил морозов", "морозов", "morozov", "mikhail" },
                voiceFolder = "Set_22_MikhailMorozov",
                arrive = "Evening, sentinel. Mikhail Morozov. Mechanic from Sector Two. Papers are on the slot.",
                defense = new[]
                {
                    "Oil stains on my jacket, nothing more. I am completely clean.",
                    "Every number on my ID is registered in the shelter ledger.",
                    "Don't trust shadows on a grainy screen—look me in the eyes.",
                    "Let me pass. The night is getting louder out here."
                },
                approved = "Thank you, friend. Stay alert.",
                denied = "Hmph... sharp eyes on that camera. Fine, I'm leaving."
            },
            // 23. Amélie Laurent (Normal)
            new DialoguePack
            {
                keywords = new[] { "amelie laurent", "amelie" },
                voiceFolder = "Set_23_AmelieLaurent",
                arrive = "Bonjour, officer. Amelie Laurent. I finally reached the checkpoint—here is my ID.",
                defense = new[]
                {
                    "My sister is already inside the shelter, you can ask her to vouch for me.",
                    "I kept my documents wrapped in plastic so the rain wouldn't ruin the ink.",
                    "I know you have to be careful, take all the time you need to check.",
                    "It's so quiet out here... please let me in as soon as you're sure."
                },
                approved = "Oh, thank you so much! I'm so relieved!",
                denied = "Wait, please! I'm completely healthy—don't turn me away!"
            },
            // 24. Arthur Pendelton (Normal)
            new DialoguePack
            {
                keywords = new[] { "arthur pendelton", "arthur", "pendelton" },
                voiceFolder = "Set_24_ArthurPendelton",
                arrive = "Good evening, young man. Arthur Pendelton. Here are my identification and pass.",
                defense = new[]
                {
                    "I'm a retired schoolteacher, not some monster from the woods. Check the stamp.",
                    "My joints ache in this damp fog, so I'd be terribly grateful if we were quick.",
                    "Every single detail on those papers is authentic, I assure you.",
                    "You're doing a brave job out here alone, officer. Truly."
                },
                approved = "Splendid. Thank you kindly, officer. Keep warm!",
                denied = "Good heavens, no! Please reconsider—my papers are spotless!"
            },
            // 25. Clara Vance (Normal)
            new DialoguePack
            {
                keywords = new[] { "clara vance", "clara" },
                voiceFolder = "Set_25_ClaraVance",
                arrive = "Officer! Clara Vance. I'm a paramedic from the south camp—here are my papers.",
                defense = new[]
                {
                    "I brought medical supplies in my pack for the shelter. Everything's legitimate.",
                    "My temperature and heart rate should be completely normal, go ahead and check.",
                    "I saw flares over the hill and came straight here without stopping.",
                    "Please open up, people inside might need these bandages."
                },
                approved = "Thanks, officer! Call over the radio if you need first aid.",
                denied = "What?! I'm a medic—my papers are real! Please check again!"
            },
            // 26. Daniel O'Connor (Normal)
            new DialoguePack
            {
                keywords = new[] { "daniel o'connor", "daniel oconnor", "o'connor", "daniel" },
                voiceFolder = "Set_26_DanielOConnor",
                arrive = "Evening, officer. Daniel O'Connor. Walked all the way from the old bridge—papers right here.",
                defense = new[]
                {
                    "I know I look rough, been on the road since dawn, but I'm clean as a whistle.",
                    "Go on, scan me, check the ID—nothing to hide here.",
                    "Heard the rescue team's coming once this fog lifts. Sure hope that's true.",
                    "Take your time, just don't leave an Irishman freezing in the mist."
                },
                approved = "Ah, brilliant! Appreciate it, officer. Stay safe now.",
                denied = "Hold on, mate! You've made a mistake—I'm not one of those things!"
            },
            // 27. Elena Petrova (Normal)
            new DialoguePack
            {
                keywords = new[] { "elena petrova", "elena", "petrova" },
                voiceFolder = "Set_27_ElenaPetrova",
                arrive = "Hello, officer. Elena Petrova. Here are my ID card and transfer pass.",
                defense = new[]
                {
                    "I worked at the weather station until the generators died. All my papers are current.",
                    "My hands are just cold, that's all. Check the biometric gauges if you're unsure.",
                    "I stayed on the main road the whole way—didn't run into any anomalies.",
                    "Please let me inside, the fog is getting thicker by the minute."
                },
                approved = "Thank you, officer. I won't forget your kindness.",
                denied = "No, please! Check my ID again, there must be some mistake!"
            },
            // 28. Hannah Bergmann (Normal)
            new DialoguePack
            {
                keywords = new[] { "hannah bergmann", "hannah", "bergmann" },
                voiceFolder = "Set_28_HannahBergmann",
                arrive = "Good evening, officer. Hannah Bergmann. I'm a botanist from Sector Three—here are my papers.",
                defense = new[]
                {
                    "I had my pass renewed yesterday morning. Every signature is genuine.",
                    "You can check my temperature and pulse—I'm completely fine, just tired.",
                    "I heard sirens earlier and hurried straight to the border post.",
                    "Thank you for keeping watch out here. May I pass?"
                },
                approved = "Thank you so much! Have a safe shift tonight.",
                denied = "Wait—why?! My documents are completely valid!"
            },
            // 29. Henrik Lindqvist (Normal)
            new DialoguePack
            {
                keywords = new[] { "henrik lindqvist", "henrik", "lindqvist" },
                voiceFolder = "Set_29_HenrikLindqvist",
                arrive = "Evening, officer. Henrik Lindqvist. Radio technician—here is my clearance folder.",
                defense = new[]
                {
                    "I've been repairing relay antennas near the valley. Everything on my ID is accurate.",
                    "No radiation exposure, steady heartbeat—you can verify on your console.",
                    "The static out there was awful tonight, glad to finally see the booth lights.",
                    "Whenever you're ready, officer. No rush—safety first."
                },
                approved = "Thank you, officer. Keep that radio close.",
                denied = "Wait, hold on! Look at my clearance code again, I'm human!"
            },
            // 30. Julian Mercer (Normal)
            new DialoguePack
            {
                keywords = new[] { "julian mercer", "julian", "mercer" },
                voiceFolder = "Set_30_JulianMercer",
                arrive = "Hey, officer. Julian Mercer. Supply runner from the west depot. Here's my paperwork.",
                defense = new[]
                {
                    "I've passed through this gate twice this month already—my papers are always clean.",
                    "Check the gauges, check the photo—everything matches up.",
                    "It's pitch black past the treeline tonight, you've got nerves of steel working here.",
                    "Mind buzzing me through? Got a heavy crate to drop off inside."
                },
                approved = "Appreciate it, man. Catch you next shift!",
                denied = "Whoa, seriously?! Come on, officer, look at my papers again!"
            },
            // 31. Linh Nguyen (Normal)
            new DialoguePack
            {
                keywords = new[] { "linh nguyen", "linh" },
                voiceFolder = "Set_31_LinhNguyen",
                arrive = "Hello, officer. Linh Nguyen. I'm a nurse transferring from the southern outpost. Here are my papers.",
                defense = new[]
                {
                    "Everything is stamped and signed by the clinic chief. Please check carefully.",
                    "I ran the last stretch because I heard strange noises in the woods.",
                    "I'm completely healthy—no fever, no radiation, nothing wrong at all.",
                    "Please let me in, it's freezing out here."
                },
                approved = "Thank you so much, officer! Please stay safe tonight.",
                denied = "No, please don't send me back out there! I'm human, I swear!"
            },
            // 32. Marcus Vance (Normal)
            new DialoguePack
            {
                keywords = new[] { "marcus vance", "marcus" },
                voiceFolder = "Set_32_MarcusVance",
                arrive = "Evening, officer. Marcus Vance. Former patrol guard—here are my ID and pass.",
                defense = new[]
                {
                    "I used to work a booth just like this one. Take your time checking everything.",
                    "All my vitals are normal and my paperwork is straight from Command.",
                    "Tough night out there—fog's rolling in low across the fence.",
                    "Ready when you are, officer."
                },
                approved = "Thanks, brother. Stay sharp at the window.",
                denied = "Hold on—you're turning away one of your own?! Check my ID again!"
            },
            // 33. Mateo Alvarez (Normal)
            new DialoguePack
            {
                keywords = new[] { "mateo alvarez", "mateo", "alvarez" },
                voiceFolder = "Set_33_MateoAlvarez",
                arrive = "Hey there, officer. Mateo Alvarez. Driver for the relief convoy—here are my documents.",
                defense = new[]
                {
                    "My truck got stuck in the mud half a mile back, so I came on foot.",
                    "Go ahead and check the gauges—steady pulse, normal temp, zero radiation.",
                    "I've got family waiting inside the shelter. Everything on my pass is legit.",
                    "Please let me through before the fog gets any worse."
                },
                approved = "Gracias, officer! You're a lifesaver!",
                denied = "No, wait! My family is in there—my papers are real!"
            },
            // 34. Nadia Kowalski (Normal)
            new DialoguePack
            {
                keywords = new[] { "nadia kowalski", "nadia", "kowalski" },
                voiceFolder = "Set_34_NadiaKowalski",
                arrive = "Good evening, officer. Nadia Kowalski. Here are my identification and shelter pass.",
                defense = new[]
                {
                    "I walked from the train yard after the last siren sounded. My papers are intact.",
                    "Please check my vitals on the panel—I am completely normal.",
                    "I didn't touch anything strange on the road, I promise.",
                    "I just want to get somewhere warm and safe for the night."
                },
                approved = "Thank you, officer. Truly, thank you.",
                denied = "Please, no! Don't lock me out in this darkness!"
            },
            // 35. Sofia Rossi (Normal)
            new DialoguePack
            {
                keywords = new[] { "sofia rossi", "sofia", "rossi" },
                voiceFolder = "Set_35_SofiaRossi",
                arrive = "Evening, officer. Sofia Rossi. I'm a radio operator from the coastal post—papers right here.",
                defense = new[]
                {
                    "Command cleared my transfer this afternoon. Every stamp is authentic.",
                    "I know this job is stressful, so please verify everything you need.",
                    "My heartbeat is steady and my documents are spotless.",
                    "Can I come inside? My coat is completely soaked from the mist."
                },
                approved = "Grazie, officer! Stay safe out here.",
                denied = "Wait—no! Why are you denying me? I did everything by the book!"
            },
            // 36. Thomas Hargreaves (Normal)
            new DialoguePack
            {
                keywords = new[] { "thomas hargreaves", "thomas", "hargreaves" },
                voiceFolder = "Set_36_ThomasHargreaves",
                arrive = "Good evening, officer. Thomas Hargreaves. Civil engineer—here are my clearance papers.",
                defense = new[]
                {
                    "I was sent to inspect the shelter's backup generators before the storm hits.",
                    "You'll find my ID, work order, and biometrics all completely in order.",
                    "Never seen fog this thick in six years. Glad your booth lights were on.",
                    "Whenever you've finished checking, officer."
                },
                approved = "Much appreciated, officer. Keep up the good work.",
                denied = "Wait a second—there must be an error! Check my papers once more!"
            }
        };

        return _cachedPacks;
    }

    /// <summary>
    /// Chuẩn hóa chuỗi (chữ thường + bỏ dấu Latin/NFD trên macOS như Élodie -> elodie, Müller -> muller, Дмитрий -> дмитрии)
    /// để ghép tên NPC 100% chính xác bất kể Unicode NFC hay NFD.
    /// </summary>
    public static string NormalizeForMatch(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        string decomposed = input.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder(decomposed.Length);
        for (int i = 0; i < decomposed.Length; i++)
        {
            char c = decomposed[i];
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }

    public static bool MatchesPack(string normalizedFullName, DialoguePack pack)
    {
        if (string.IsNullOrEmpty(normalizedFullName) || pack.keywords == null) return false;
        for (int k = 0; k < pack.keywords.Length; k++)
        {
            string kw = pack.keywords[k];
            if (!string.IsNullOrEmpty(kw) && normalizedFullName.Contains(kw))
            {
                return true;
            }
        }
        return false;
    }
}
