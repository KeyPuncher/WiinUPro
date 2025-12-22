using System;

namespace NintrollerLib
{

    // Balance Board
    //if (offset == 0)
    //    return;

    //raw.TopRight     = (short)((short)r[offset    ] << 8 | r[offset + 1]);
    //raw.BottomRight  = (short)((short)r[offset + 2] << 8 | r[offset + 3]);
    //raw.TopLeft      = (short)((short)r[offset + 4] << 8 | r[offset + 5]);
    //raw.BottomLeft   = (short)((short)r[offset + 6] << 8 | r[offset + 7]);

    // Calculate other members (like weight distribution)

    /// <summary>
    /// Represents a circular boundry
    /// </summary>
    public struct CircularBoundry : INintrollerBounds
    {
        /// <summary>Center X of circle</summary>
        public int center_x;
        /// <summary>Center Y of circle</summary>
        public int center_y;
        /// <summary>Size of the circle</summary>
        public int radius;

        /// <summary>
        /// Creates a circular boundry with the given parameters.
        /// </summary>
        /// <param name="center_x">Center point X</param>
        /// <param name="center_y">Center point Y</param>
        /// <param name="radius">Size of the boundy</param>
        public CircularBoundry(int center_x, int center_y, int radius)
        {
            this.center_x = center_x;
            this.center_y = center_y;
            this.radius = radius;
        }

        /// <summary>
        /// Checks if point is within boundry.
        /// </summary>
        /// <param name="x">X point</param>
        /// <param name="y">Y point</param>
        /// <returns>True if within boundry</returns>
        public bool InBounds(float x, float y = 0)
        {
            var dist = Math.Sqrt(Math.Pow(center_x - x, 2) + Math.Pow(center_y - y, 2));

            if (dist <= radius) 
                return true;
            else 
                return false;
        }
    }

    /// <summary>
    /// Represents a square/rectangular boundry
    /// </summary>
    public struct SquareBoundry : INintrollerBounds
    {
        /// <summary>Center X point of box</summary>
        public int center_x;
        /// <summary>Center Y point of box</summary>
        public int center_y;
        /// <summary>Width of box</summary>
        public int width;
        /// <summary>Height of box</summary>
        public int height;

        /// <summary>
        /// Creates a bounding area based on the given parameters.
        /// </summary>
        /// <param name="x">Center X</param>
        /// <param name="y">Center Y</param>
        /// <param name="w">Width</param>
        /// <param name="h">Height</param>
        public SquareBoundry(int x, int y, int w, int h)
        {
            center_x = x;
            center_y = y;
            width = w;
            height = h;
        }

        /// <summary>
        /// Checks if the given point is in the boundry
        /// </summary>
        /// <param name="x">X value</param>
        /// <param name="y">Y value</param>
        /// <returns>True if within the boundry</returns>
        public bool InBounds(float x, float y = 0)
        {
            if (x > (center_x - width/2) && x < (center_x + width/2))
            {
                if (y > (center_y - height/2) && y < (center_y + height/2))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public struct ZonePoint
    {
        public float X;
        public float Y;
    }

    public struct RectangularZone
    {
        /// <summary>
        /// Makes up where the expected center pont is.
        /// </summary>
        public int centerX, centerY;
        /// <summary>
        /// Defines the area in which the output is (0, 0).
        /// </summary>
        public int deadX, deadY, deadWidth, deadHeight;
        /// <summary>
        /// Defines the outter space where the output is (1, 1).
        /// </summary>
        public int limitMinX, limitMaxX, limitMinY, limitMaxY;
        
        public ZonePoint Evaluate(int rawX, int rawY)
        {
            var result = new ZonePoint { X = 0, Y = 0 };

            // Deadzone check
            if (rawX > (deadX - deadWidth / 2) && rawX < (deadX + deadWidth / 2))
            {
                if (rawY > (deadY - deadHeight / 2) && rawY < (deadY + deadWidth / 2))
                {
                    return result;
                }
            }

            // Evaluate X
            if (rawX >= limitMaxX)
            {
                result.X = 1f;
            }
            else if (rawX <= limitMinX)
            {
                result.X = -1f;
            }
            else if (rawX > centerX)
            {
                float range = limitMaxX - centerX;
                result.X = range == 0 ? 0 : (limitMaxX - rawX) / range;
            }
            else
            {
                float range = centerX - limitMinX;
                result.X = range == 0 ? 0 : (rawX - limitMinX) / range;
            }

            // Evaluate Y
            if (rawY >= limitMaxY)
            {
                result.Y = 1f;
            }
            else if (rawY <= limitMinY)
            {
                result.Y = -1f;
            }
            else if (rawY > centerY)
            {
                float range = limitMaxY - centerY;
                result.Y = range == 0 ? 0 : (limitMaxY - rawX) / range;
            }
            else
            {
                float range = centerY - limitMinY;
                result.Y = range == 0 ? 0 : (rawY - limitMinY) / range;
            }

            return result;
        }
    }
}
