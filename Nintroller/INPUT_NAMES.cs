namespace NintrollerLib
{
    public static class INPUT_NAMES
    {
        public static class WIIMOTE
        {
            public const string A           = "wA";
            public const string B           = "wB";
            public const string ONE         = "wONE";
            public const string TWO         = "wTWO";

            // dpad when wiimote is vertical
            public const string UP          = "wUP";
            public const string DOWN        = "wDOWN";
            public const string LEFT        = "wLEFT";
            public const string RIGHT       = "wRIGHT";

            public const string MINUS       = "wMINUS";
            public const string PLUS        = "wPLUS";
            public const string HOME        = "wHOME";

            // Accelerometer
            public const string ACC_X       = "wAccX";
            public const string ACC_Y       = "wAccY";
            public const string ACC_Z       = "wAccZ";
            // tilting the controler with the wrist
            public const string TILT_RIGHT  = "wTILTRIGHT";
            public const string TILT_LEFT   = "wTILTLEFT";
            public const string TILT_UP     = "wTILTUP";
            public const string TILT_DOWN   = "wTILTDOWN";
            public const string FACE_UP     = "wTILTFACEUP";
            public const string FACE_DOWN   = "wTILTFACEDOWN";

            // Pointer from IR camera
            public const string IR_X        = "wIRX";
            public const string IR_Y        = "wIRY";
            public const string IR_X_NoDZ   = "wIRXNoDZ";
            public const string IR_Y_NoDZ   = "wIRYNoDZ";
            public const string IR_UP       = "wIRUP";
            public const string IR_DOWN     = "wIRDOWN";
            public const string IR_LEFT     = "wIRLEFT";
            public const string IR_RIGHT    = "wIRRIGHT";
        }

        public static class NUNCHUK
        {
            public const string C            = "nC";
            public const string Z            = "nZ";

            public const string JOY_X        = "nJoyX";
            public const string JOY_Y        = "nJoyY";

            public const string UP           = "nUP";
            public const string DOWN         = "nDOWN";
            public const string LEFT         = "nLEFT";
            public const string RIGHT        = "nRIGHT";

            public const string ACC_X        = "nAccX";
            public const string ACC_Y        = "nAccY";
            public const string ACC_Z        = "nAccZ";
            // tilting the controler with the wrist
            public const string TILT_RIGHT   = "nTILTRIGHT";
            public const string TILT_LEFT    = "nTILTLEFT";
            public const string TILT_UP      = "nTILTUP";
            public const string TILT_DOWN    = "nTILTDOWN";
            public const string FACE_UP      = "nTILTFACEUP";
            public const string FACE_DOWN    = "nTILTFACEDOWN";
        }

        public static class CLASSIC_CONTROLLER
        {
            public const string A      = "ccA";
            public const string B      = "ccB";
            public const string X      = "ccX";
            public const string Y      = "ccY";

            public const string UP     = "ccUP";
            public const string DOWN   = "ccDOWN";
            public const string LEFT   = "ccLEFT";
            public const string RIGHT  = "ccRIGHT";

            public const string L      = "ccL";
            public const string R      = "ccR";
            public const string ZL     = "ccZL";
            public const string ZR     = "ccZR";

            public const string LX     = "ccLX";
            public const string LY     = "ccLY";
            public const string RX     = "ccRX";
            public const string RY     = "ccRY";

            public const string LUP    = "ccLUP";
            public const string LDOWN  = "ccLDOWN";
            public const string LLEFT  = "ccLLEFT";
            public const string LRIGHT = "ccLRIGHT";

            public const string RUP    = "ccRUP";
            public const string RDOWN  = "ccRDOWN";
            public const string RLEFT  = "ccRLEFT";
            public const string RRIGHT = "ccRRIGHT";

            public const string LT     = "ccLT";
            public const string RT     = "ccRT";
            public const string LFULL  = "ccLFULL";
            public const string RFULL  = "ccRFULL";

            public const string SELECT = "ccSELECT";
            public const string START  = "ccSTART";
            public const string HOME   = "ccHOME";
        }

        public static class CLASSIC_CONTROLLER_PRO
        {
            public const string A      = "ccpA";
            public const string B      = "ccpB";
            public const string X      = "ccpX";
            public const string Y      = "ccpY";

            public const string UP     = "ccpUP";
            public const string DOWN   = "ccpDOWN";
            public const string LEFT   = "ccpLEFT";
            public const string RIGHT  = "ccpRIGHT";

            public const string L      = "ccpL";
            public const string R      = "ccpR";
            public const string ZL     = "ccpZL";
            public const string ZR     = "ccpZR";

            public const string LX     = "ccpLX";
            public const string LY     = "ccpLY";
            public const string RX     = "ccpRX";
            public const string RY     = "ccpRY";

            public const string LUP    = "ccpLUP";
            public const string LDOWN  = "ccpLDOWN";
            public const string LLEFT  = "ccpLLEFT";
            public const string LRIGHT = "ccpLRIGHT";

            public const string RUP    = "ccpRUP";
            public const string RDOWN  = "ccpRDOWN";
            public const string RLEFT  = "ccpRLEFT";
            public const string RRIGHT = "ccpRRIGHT";

            public const string SELECT = "ccpSELECT";
            public const string START  = "ccpSTART";
            public const string HOME   = "ccpHOME";
        }

        public static class PRO_CONTROLLER
        {
            public const string A      = "proA";
            public const string B      = "proB";
            public const string X      = "proX";
            public const string Y      = "proY";

            public const string UP     = "proUP";
            public const string DOWN   = "proDOWN";
            public const string LEFT   = "proLEFT";
            public const string RIGHT  = "proRIGHT";

            public const string L      = "proL";
            public const string R      = "proR";
            public const string ZL     = "proZL";
            public const string ZR     = "proZR";

            public const string LX     = "proLX";
            public const string LY     = "proLY";
            public const string RX     = "proRX";
            public const string RY     = "proRY";

            public const string LUP    = "proLUP";
            public const string LDOWN  = "proLDOWN";
            public const string LLEFT  = "proLLEFT";
            public const string LRIGHT = "proLRIGHT";

            public const string RUP    = "proRUP";
            public const string RDOWN  = "proRDOWN";
            public const string RLEFT  = "proRLEFT";
            public const string RRIGHT = "proRRIGHT";

            public const string LS     = "proLS";
            public const string RS     = "proRS";

            public const string SELECT = "proSELECT";
            public const string START  = "proSTART";
            public const string HOME   = "proHOME";
        }

        public static class GUITAR
        {
            public const string GREEN = "gutG";
            public const string RED = "gutR";
            public const string YELLOW = "gutY";
            public const string BLUE = "gutB";
            public const string ORANGE = "gutO";

            public const string STRUM_UP = "gutSUp";
            public const string STRUM_DOWN = "gutSDown";
            public const string PLUS = "gutPLUS";
            public const string MINUS = "gutMINUS";

            public const string WHAMMY = "gutW";
            public const string WHAMMY_BAR = "gutWT";
            public const string WHAMMY_FULL = "gutWFULL";

            public const string JOY_X = "gutJoyX";
            public const string JOY_Y = "gutJoyY";

            public const string UP = "gutUP";
            public const string DOWN = "gutDOWN";
            public const string LEFT = "gutLEFT";
            public const string RIGHT = "gutRIGHT";

            public const string TOUCH_1 = "gutT1";
            public const string TOUCH_2 = "gutT2";
            public const string TOUCH_3 = "gutT3";
            public const string TOUCH_4 = "gutT4";
            public const string TOUCH_5 = "gutT5";
        }

        public static class TAIKO_DRUM
        {
            public const string CENTER_LEFT = "takL";
            public const string CENTER_RIGHT = "takR";
            public const string RIM_LEFT = "takRimL";
            public const string RIM_RIGHT = "takRimR";
        }

        public static class DRUMS
        {
            public const string RED = "drmR";
            public const string RED_SOFT = "drmR_Soft";
            public const string RED_MED = "drmR_Med";
            public const string RED_HARD = "drmR_Hard";

            public const string BLUE = "drmB";
            public const string BLUE_SOFT = "drmB_Soft";
            public const string BLUE_MED = "drmB_Med";
            public const string BLUE_HARD = "drmB_Hard";

            public const string GREEN = "drmG";
            public const string GREEN_SOFT = "drmG_Soft";
            public const string GREEN_MED = "drmG_Med";
            public const string GREEN_HARD = "drmG_Hard";

            public const string YELLOW = "drmY";
            public const string YELLOW_SOFT = "drmY_Soft";
            public const string YELLOW_MED = "drmY_Med";
            public const string YELLOW_HARD = "drmY_Hard";

            public const string ORANGE = "drmO";
            public const string ORANGE_SOFT = "drmO_Soft";
            public const string ORANGE_MED = "drmO_Med";
            public const string ORANGE_HARD = "drmO_Hard";

            public const string PEDAL = "drmP";
            public const string PEDAL_SOFT = "drmP_Soft";
            public const string PEDAL_MED = "drmP_Med";
            public const string PEDAL_HARD = "drmP_Hard";

            public const string MINUS = "drmMINUS";
            public const string PLUS = "drmPLUS";
            public const string VELOCITY = "drmVel";

            public const string JOY_X = "drmJoyX";
            public const string JOY_Y = "drmJoyY";
            public const string UP = "drmUP";
            public const string DOWN = "drmDOWN";
            public const string LEFT = "drmLEFT";
            public const string RIGHT = "drmRIGHT";
        }

        public static class TURNTABLE
        {
            public const string LEFT_GREEN = "ttLG";
            public const string LEFT_RED = "ttLR";
            public const string LEFT_BLUE = "ttLB";
            public const string RIGHT_GREEN = "ttRG";
            public const string RIGHT_RED = "ttRR";
            public const string RIGHT_BLUE = "ttRB";

            public const string EUPHORIA = "ttE";
            public const string MINUS = "ttMINUS";
            public const string PLUS = "ttPLUS";

            public const string LEFT_PLATTER = "ttL";
            public const string LEFT_PLATTER_CW = "ttLCW";
            public const string LEFT_PLATTER_CCW = "ttLCCW";
            public const string RIGHT_PLATTER = "ttR";
            public const string RIGHT_PLATTER_CW = "ttRCW";
            public const string RIGHT_PLATTER_CCW = "ttRCCW";

            public const string CROSSFADER = "ttCF";
            public const string CROSSFADER_LEFT = "ttCFL";
            public const string CROSSFADER_RIGHT = "ttCFR";

            public const string EFFECTS_DIAL = "ttDial";
            public const string EFFECTS_DIAL_CW = "ttDialCW";
            public const string EFFECTS_DIAL_CCW = "ttDialCCW";

            public const string JOY_X = "ttJoyX";
            public const string JOY_Y = "ttJoyY";
            public const string UP = "ttUP";
            public const string DOWN = "ttDOWN";
            public const string LEFT = "ttLEFT";
            public const string RIGHT = "ttRIGHT";
        }

        public static class DRAW_TABLET
        {
            public const string X = "dtX";
            public const string Y = "dtY";
            public const string PRESSURE = "dtP";
            public const string TIP = "dtTIP";
            public const string BTN1 = "dtB1";
            public const string BTN2 = "dtB2";
        }

        public static class BALANCE_BOARD
        {
            public const string COG_X = "bbX";
            public const string COG_Y = "bbY";
            public const string WEIGHT_KG = "bbW";
            public const string CORNER_TL = "bbTL";
            public const string CORNER_TR = "bbTR";
            public const string CORNER_BL = "bbBL";
            public const string CORNER_BR = "bbBR";
            public const string LEFT = "bbL";
            public const string RIGHT = "bbR";
            public const string TOP = "bbT";
            public const string BOTTOM = "bbB";
        }

        public static class MOTION_PLUS
        {
            public const string PREFIX = "mp";

            // Semantic pointing directions used by the controller context menu.
            public const string UP      = "mpUP";
            public const string DOWN    = "mpDOWN";
            public const string LEFT    = "mpLEFT";
            public const string RIGHT   = "mpRIGHT";

            public const string RAW_X   = "mpRawX";
            public const string RAW_Y   = "mpRawY";
            public const string RAW_Z   = "mpRawZ";

            // Whole bidirectional axes (-1 to +1)
            public const string SPEED_X = "mpSpeedX";
            public const string SPEED_Y = "mpSpeedY";
            public const string SPEED_Z = "mpSpeedZ";

            public const string ANGLE_X = "mpAngleX";
            public const string ANGLE_Y = "mpAngleY";
            public const string ANGLE_Z = "mpAngleZ";

            // Reset-relative controller pointing vector (-1 to +1 per component)
            public const string POINTING_X = "mpPointingX";
            public const string POINTING_Y = "mpPointingY";
            public const string POINTING_Z = "mpPointingZ";
            public const string POINTER_X = "mpPointerX";
            public const string POINTER_Y = "mpPointerY";

            // Split speed axes (0 to +1 each)
            public const string SPEED_X_POS = "mpSpeedXPos"; // Pitch up
            public const string SPEED_X_NEG = "mpSpeedXNeg"; // Pitch down
            public const string SPEED_Y_POS = "mpSpeedYPos"; // Yaw left
            public const string SPEED_Y_NEG = "mpSpeedYNeg"; // Yaw right
            public const string SPEED_Z_POS = "mpSpeedZPos"; // Roll forward
            public const string SPEED_Z_NEG = "mpSpeedZNeg"; // Roll backward

            // Split angle axes (0 to +1 each)
            public const string ANGLE_X_POS = "mpAngleXPos"; // Pitch up half
            public const string ANGLE_X_NEG = "mpAngleXNeg"; // Pitch down half
            public const string ANGLE_Y_POS = "mpAngleYPos"; // Yaw left half
            public const string ANGLE_Y_NEG = "mpAngleYNeg"; // Yaw right half
            public const string ANGLE_Z_POS = "mpAngleZPos"; // Roll forward half
            public const string ANGLE_Z_NEG = "mpAngleZNeg"; // Roll backward half

            // Held orientation posture states (0 or 1)
            public const string POSTURE_UPRIGHT     = "mpPostureUpright";
            public const string POSTURE_LEFT_SIDE   = "mpPostureLeftSide";
            public const string POSTURE_RIGHT_SIDE  = "mpPostureRightSide";
            public const string POSTURE_UPSIDE_DOWN = "mpPostureUpsideDown";

            // Universal world-space flick / tap impulses (0 or 1 pulse)
            public const string FLICK_UP         = "mpFlickUp";
            public const string FLICK_DOWN       = "mpFlickDown";
            public const string FLICK_LEFT       = "mpFlickLeft";
            public const string FLICK_RIGHT      = "mpFlickRight";
            public const string FLICK_UP_LEFT    = "mpFlickUpLeft";
            public const string FLICK_UP_RIGHT   = "mpFlickUpRight";
            public const string FLICK_DOWN_LEFT  = "mpFlickDownLeft";
            public const string FLICK_DOWN_RIGHT = "mpFlickDownRight";
            public const string FLICK_ROLL_LEFT  = "mpFlickRollLeft";
            public const string FLICK_ROLL_RIGHT = "mpFlickRollRight";

            // Orientation-qualified world-space flick impulses (0 or 1 pulse)
            public const string UPRIGHT_FLICK_UP    = "mpUprightFlickUp";
            public const string UPRIGHT_FLICK_DOWN  = "mpUprightFlickDown";
            public const string UPRIGHT_FLICK_LEFT  = "mpUprightFlickLeft";
            public const string UPRIGHT_FLICK_RIGHT = "mpUprightFlickRight";

            public const string LEFT_SIDE_FLICK_UP    = "mpLeftSideFlickUp";
            public const string LEFT_SIDE_FLICK_DOWN  = "mpLeftSideFlickDown";
            public const string LEFT_SIDE_FLICK_LEFT  = "mpLeftSideFlickLeft";
            public const string LEFT_SIDE_FLICK_RIGHT = "mpLeftSideFlickRight";

            public const string RIGHT_SIDE_FLICK_UP    = "mpRightSideFlickUp";
            public const string RIGHT_SIDE_FLICK_DOWN  = "mpRightSideFlickDown";
            public const string RIGHT_SIDE_FLICK_LEFT  = "mpRightSideFlickLeft";
            public const string RIGHT_SIDE_FLICK_RIGHT = "mpRightSideFlickRight";

            public const string UPSIDE_DOWN_FLICK_UP    = "mpUpsideDownFlickUp";
            public const string UPSIDE_DOWN_FLICK_DOWN  = "mpUpsideDownFlickDown";
            public const string UPSIDE_DOWN_FLICK_LEFT  = "mpUpsideDownFlickLeft";
            public const string UPSIDE_DOWN_FLICK_RIGHT = "mpUpsideDownFlickRight";

            // Custom teachable gesture slots (0 or 1 pulse)
            public const string GESTURE_1 = "mpGesture1";
            public const string GESTURE_2 = "mpGesture2";
            public const string GESTURE_3 = "mpGesture3";
            public const string GESTURE_4 = "mpGesture4";
            public const string GESTURE_5 = "mpGesture5";
            public const string GESTURE_6 = "mpGesture6";
            public const string GESTURE_7 = "mpGesture7";
            public const string GESTURE_8 = "mpGesture8";
        }


        public static class GCN_ADAPTER
        {
            public const string PORT_1_CONNECTED = "1_gcnENABLED";
            public const string PORT_2_CONNECTED = "2_gcnENABLED";
            public const string PORT_3_CONNECTED = "3_gcnENABLED";
            public const string PORT_4_CONNECTED = "4_gcnENABLED";

            public const string PORT_1_PREFIX = "1_";
            public const string PORT_2_PREFIX = "2_";
            public const string PORT_3_PREFIX = "3_";
            public const string PORT_4_PREFIX = "4_";
        }

        public static class GCN_CONTROLLER
        {
            public const string A         = "gcnA";
            public const string B         = "gcnB";
            public const string X         = "gcnX";
            public const string Y         = "gcnY";

            public const string UP        = "gcnUP";
            public const string DOWN      = "gcnDOWN";
            public const string LEFT      = "gcnLEFT";
            public const string RIGHT     = "gcnRIGHT";

            public const string L         = "gcnL";
            public const string R         = "gcnR";
            public const string Z         = "gcnZ";
            public const string START     = "gcnSTART";

            public const string LT        = "gcnLT";
            public const string RT        = "gcnRT";
            public const string LFULL     = "gcnLFULL";
            public const string RFULL     = "gcnRFULL";

            public const string JOY_X     = "gcnJoyX";
            public const string JOY_Y     = "gcnJoyY";
            public const string C_X       = "gcnCX";
            public const string C_Y       = "gcnCY";

            public const string JOY_UP    = "gcnJOY_UP";
            public const string JOY_DOWN  = "gcnJOY_DOWN";
            public const string JOY_LEFT  = "gcnJOY_LEFT";
            public const string JOY_RIGHT = "gcnJOY_RIGHT";

            public const string C_UP      = "gcnC_UP";
            public const string C_DOWN    = "gcnC_DOWN";
            public const string C_LEFT    = "gcnC_LEFT";
            public const string C_RIGHT   = "gcnC_RIGHT";
        }
    }
}
