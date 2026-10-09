#import <UIKit/UIKit.h>

// Lightweight iOS haptic bridge for Unity.
// Uses UIImpactFeedbackGenerator for the subtle "button press" tick feel.

static UIImpactFeedbackGenerator *_lightImpactGenerator = nil;

extern "C" {

void _PlayHapticLight()
{
    if (@available(iOS 10.0, *))
    {
        if (_lightImpactGenerator == nil)
        {
            _lightImpactGenerator = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        }

        [_lightImpactGenerator prepare];
        [_lightImpactGenerator impactOccurred];
    }
}

}
