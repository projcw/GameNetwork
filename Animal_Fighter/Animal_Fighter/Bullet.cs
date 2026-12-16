using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace Animal_Fighter
{
    public class Bullet
    {
        public int Id;
        public int OwnerId;
        public int X;
        public int Y;
        public int Dx;
        public int Dy;
        public int Damage = 20;   // 쏠 때 공격력 (보석 강화면 40)
    }
}
