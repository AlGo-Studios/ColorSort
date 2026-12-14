#import <UIKit/UIKit.h>

static void TriggerLightImpactOnMainThread(void)
{
    if (@available(iOS 10.0, *))
    {
        static UIImpactFeedbackGenerator *generator = nil;
        if (generator == nil)
        {
            generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        }
        [generator prepare];
        [generator impactOccurred];
    }
}

extern "C" void _HapticLight(void)
{
    if ([NSThread isMainThread])
    {
        TriggerLightImpactOnMainThread();
    }
    else
    {
        dispatch_async(dispatch_get_main_queue(), ^{
            TriggerLightImpactOnMainThread();
        });
    }
}
