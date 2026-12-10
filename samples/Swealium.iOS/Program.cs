namespace Swealium.iOSSample;

public static class Program
{
    // SwealiumApplication.Run enters UIKit through SDL_RunApp on iOS, then runs the normal Swealium loop
    // on the main thread. It must be called from Main, before anything else touches UIKit.
    public static void Main(string[] args) => Swealium.MobileSample.MobileDemo.Run();
}
