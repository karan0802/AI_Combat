namespace CrossReality.Input
{
    /// <summary>Remembers a button press until one simulation tick consumes it.</summary>
    public struct PressLatch
    {
        private bool _pressed;

        public void Press() => _pressed = true;

        public bool Consume()
        {
            var pressed = _pressed;
            _pressed = false;
            return pressed;
        }
    }
}
