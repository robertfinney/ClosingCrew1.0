1. Create a new Goal Agent.
2. Have the Goal Agent use a priority_score() function using weighted scoring, as defined below:

def priority_score(impact, urgency, confidence, risk):
    """
    All inputs scored from 0 to 10.
    Higher scores = higher priority.
    """
    score = (
        0.35 * impact +
        0.25 * urgency +
        0.25 * confidence -
        0.15 * risk
    )
    return round(max(0, score), 2)

3. Have Goal Agent first compare the GDD against the existing implementation in ClosingCrew.unity scene. Have Goal Agent identify confirmed missing features, and then score those gaps. 
4. One important distinction: unverified doesn't mean missing. If the Goal Agent finds no confirmed gaps, it should report that rather than inventing problems just to generate code.
5. The Goal Agent tackles the highest-priority confirmed gap first, subject to dependencies and approval by human studio director.
6. Enable the Goal agent to write the code for the approved missing file/feature.
7. Have the Goal Agent re-scan the codebase after each write and stop when all requirements are met.
8. Have the Goal Agent write a short document explaining what feature the Goal Agent built, and why the agent selected that specific feature.
