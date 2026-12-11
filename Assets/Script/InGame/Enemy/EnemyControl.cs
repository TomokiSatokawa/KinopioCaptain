using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;

public class EnemyControl : MonoBehaviour
{
    [SerializeField] private Transform[] _patrolPoints;
    [SerializeField] private NavMeshAgent _agent;
    [SerializeField] private Transform _target;
    [SerializeField] private float _range = 8;
    [SerializeField] private float _halfDeg = 30;

    private float _dot;

    private float _halfRad;
    private float _cosA;
    private EnemyActionState _actionState = new EnemyActionState();

    private int _currentPoint = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _halfRad = _halfDeg * Mathf.Deg2Rad;
        _cosA = Mathf.Cos(_halfRad);

        _agent = GetComponent<NavMeshAgent>();
        _actionState = EnemyActionState.Patrol;
        _agent.isStopped = false;
        _agent.SetDestination(_patrolPoints[_currentPoint].position);
    }

    // Update is called once per frame
    void Update()
    {
        CheckTargetRange();

        if(_actionState == EnemyActionState.Patrol)
        {
            Patrol();
        }
    }

    private void CheckTargetRange()
    {
        if ((_target.position - transform.position).sqrMagnitude <= _range * _range)
        {
            _dot = Vector3.Dot(transform.forward, (_target.position - transform.position).normalized);

            if (_dot > _cosA)
            {
                if (CheckWall())
                {
                    _actionState = EnemyActionState.Chase;
                    _agent.SetDestination(_target.position);
                }
            }
            else
            {
                _actionState = EnemyActionState.Patrol;
                ReturnToPatrol();
            }
        }
        else
        {
            _actionState = EnemyActionState.Patrol;
            ReturnToPatrol();
        }
    }

    private void Patrol()
    {
        if(!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance)
        {
            _currentPoint = (_currentPoint + 1) % _patrolPoints.Length;

            _agent.SetDestination(_patrolPoints[_currentPoint].position);
        }
    }

    private void ReturnToPatrol()
    {
        if(_actionState == EnemyActionState.Chase)
        {
            _actionState = EnemyActionState.Patrol;
            _agent.SetDestination(_patrolPoints[_currentPoint].position);
        }

        _agent.isStopped = false;
    }

    private bool CheckWall()
    {
        Vector3 dir = _target.position - transform.position;

        RaycastHit hit;
        if (Physics.Raycast(transform.position, dir.normalized, out hit, _range))
        {
            if (hit.transform == _target)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        return false;
    }
}

public enum EnemyActionState
{
    Chase,
    Patrol,
}
