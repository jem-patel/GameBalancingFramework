using System;

namespace GameBalancer.Framework
{
    [AttributeUsage(AttributeTargets.Field)]
    public class BalancerAttribute : Attribute
    {
        public bool Modifiable;

        public BalancerAttribute()
        {
            Modifiable = true;
        }
    }
}
