using System.Collections.Generic;
using TombLib.Types;

namespace TombLib.Wad
{
    public class WadStateChange
    {
        public ushort StateId { get; set; }
        public List<WadAnimDispatch> Dispatches { get; private set; } = new List<WadAnimDispatch>();

        public WadStateChange Clone()
        {
            var stateChange = (WadStateChange)MemberwiseClone();
            stateChange.Dispatches = Dispatches.ConvertAll(dispatch => dispatch.Clone());

            return stateChange;
        }
    }
}
